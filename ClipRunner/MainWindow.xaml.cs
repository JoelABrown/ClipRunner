using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Mooseware.Tachnit.AtemApi;
using Mooseware.ClipRunner.Controls;
using Mooseware.ClipRunner.Themes.Styles;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        /// <summary>
        /// Timer for ticking during video playback to monitor video progress and update the playback display
        /// </summary>
        private readonly DispatcherTimer _heartbeat;

        /// <summary>
        /// Timer for holding back the command to TakeClip on the ATEM to allow VLC to spool up a video
        /// </summary>
        private readonly DispatcherTimer _spoolup;

        /// <summary>
        /// Timer for watching the clock and starting the cued clip automatically if that is how the clip is configured
        /// </summary>
        private readonly DispatcherTimer _autostart;

        private const string _singleDecimalFormat = "0.#";

        /// <summary>
        /// The ATEM Switcher controller which wraps the necessary parts of the ATEM API
        /// </summary>
        private Switcher _atemSwitcher;

        /// <summary>
        /// A list of videos to be played
        /// </summary>
        public Playlist LoadedPlayList{ get; private set; }

        /// <summary>
        /// The name of the playlist file which is currently loaded (if any)
        /// </summary>
        public string PlaylistFilespec { get; private set; }

        /// <summary>
        /// The window where videos are played
        /// </summary>
        private readonly Viewer _videoViewport = new();

        /// <summary>
        /// The window where video preview images and other information overlays are displayed
        /// </summary>
        private readonly PreviewViewer _previewViewport = new();

        /// <summary>
        /// The amount of time to wait between starting a video and cutting to the video on the ATEM
        /// </summary>
        private int _spoolUpDelayInMilliseconds;

        /// <summary>
        /// Sentinel to prevent endless looping on setting the When Done button to match the Playlist (c.f. manually changing it in the UI)
        /// </summary>
        private bool _displayUpdating = false;

        /// <summary>
        /// Sentinel to prevent null reference errors for instance variables during InitializeComponent().
        /// </summary>
        private readonly bool _initializing = true;

        /// <summary>
        /// Sentinel to prevent assuming the playback has finished when it hasn't started yet.
        /// </summary>
        private bool _playbackStarted = false;

        /// <summary>
        /// The time on or after which the TakeClip method should be called on the ATEM accounting for spool up time.
        /// </summary>
        private DateTime _TimeToTakeTheClip;

        /// <summary>
        /// The date and time of day when the currently cued clip is to be automatically started
        /// Uses DateTime.MaxValue as the default (i.e. not waiting to automatically start a clip)
        /// </summary>
        private DateTime _CuedAutoStartTime = DateTime.MaxValue;

        /// <summary>
        /// The last time the manual snapshot refresh button was pressed. Used to decide whether to increase the time allowed to get the snapshot.
        /// </summary>
        private DateTime _LastManualSnapshotRefresh = DateTime.Now;

        /// <summary>
        /// Format string to use for displaying time of day in 24 hour format.
        /// </summary>
        private const string TwentyFourHourClockFormat = "HH:mm:ss";

        public MainWindow()
        {
            InitializeComponent();

            _heartbeat = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(100)
            };
            _heartbeat.Tick += Heartbeat_Tick;

            _spoolup = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(10)
            };
            _spoolup.Tick += SpoolUp_Tick;

            _autostart = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(1000)
            };
            _autostart.Tick += AutoStart_Tick;

            LoadedPlayList = new Playlist();
            LoadedPlayList.CurrentItemChangedEvent += LoadedPlayList_CurrentItemChangedEvent;
            PlaylistFilespec = string.Empty;

            _videoViewport.Show();

            _previewViewport.WindowState = WindowState.Minimized;
            _previewViewport.Show();

            _initializing = false;
            FileLoadingLabel.Content = string.Empty;
            SetCmdStatus();
        }

        /// <summary>
        /// Load the settings from local storage or apply defaults, if necessary.
        /// </summary>
        private void LoadSettings()
        {
            bool dirty = false;

            LocalConfiguration.Load();
            // Set default values if they aren't covered in the local settings
            // (but only where this is appropriate)
            //
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.AtemIpAddress))
            {
                LocalConfiguration.Settings.AtemIpAddress = Properties.Settings.Default.AtemIpAddress;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.Input1Name))
            {
                LocalConfiguration.Settings.Input1Name = Properties.Settings.Default.Input1Name;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.Input2Name))
            {
                LocalConfiguration.Settings.Input2Name = Properties.Settings.Default.Input2Name;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.InputMP1Name))
            {
                LocalConfiguration.Settings.InputMP1Name = Properties.Settings.Default.InputMP1Name;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.InputMP2Name))
            {
                LocalConfiguration.Settings.InputMP2Name = Properties.Settings.Default.InputMP2Name;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.InputClipName))
            {
                LocalConfiguration.Settings.InputClipName = Properties.Settings.Default.InputClipName;
                dirty = true;
            }
            if (LocalConfiguration.Settings.SpoolupDelay <= 0)
            {
                LocalConfiguration.Settings.SpoolupDelay = Properties.Settings.Default.SpoolupDelay;
                dirty = true;
            }
            _spoolUpDelayInMilliseconds = (int)(LocalConfiguration.Settings.SpoolupDelay * 1000);
            if (LocalConfiguration.Settings.CountdownWarning <= 0)
            {
                LocalConfiguration.Settings.CountdownWarning = Properties.Settings.Default.CountdownWarning;
                dirty = true;
            }
            if (LocalConfiguration.Settings.PreviewWindowHeight <= 0)
            {
                LocalConfiguration.Settings.PreviewWindowHeight = _previewViewport.Height;
                dirty = true;
            }
            if (LocalConfiguration.Settings.PreviewWindowWidth <= 0)
            {
                LocalConfiguration.Settings.PreviewWindowWidth = _previewViewport.Width;
                dirty = true;
            }
            if (LocalConfiguration.Settings.ViewerWindowHeight <= 0)
            {
                LocalConfiguration.Settings.ViewerWindowHeight = _videoViewport.Height;
                dirty = true;
            }
            if (LocalConfiguration.Settings.ViewerWindowWidth <= 0)
            {
                LocalConfiguration.Settings.ViewerWindowWidth = _videoViewport.Width;
                dirty = true;
            }

            if (dirty)
            {
                LocalConfiguration.Save();
            }
        }

        /// <summary>
        /// Establish an API connection with the ATEM video switcher
        /// </summary>
        private void ConnectToAtem()
        {
            List<string> macros = [];

            // Apply ATEM settings and start the switcher connection.
            _atemSwitcher = new Switcher(
                LocalConfiguration.Settings.AtemIpAddress,
                LocalConfiguration.Settings.Input1Name,
                LocalConfiguration.Settings.Input2Name,
                LocalConfiguration.Settings.InputMP1Name,
                LocalConfiguration.Settings.InputMP2Name,
                LocalConfiguration.Settings.InputClipName);
            if (_atemSwitcher.IsReady)
            {
                AtemApiStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Green;

                if (_atemSwitcher.Input1Ready)
                {
                    Input1StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Green;
                }
                else
                {
                    Input1StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                }
                if (_atemSwitcher.Input2Ready)
                {
                    Input2StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Green;
                }
                else
                {
                    Input2StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                }
                if (_atemSwitcher.InputMP1Ready)
                {
                    InputMP1StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Green;
                }
                else
                {
                    InputMP1StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                }
                if (_atemSwitcher.InputMP2Ready)
                {
                    InputMP2StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Green;
                }
                else
                {
                    InputMP2StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                }
                if (_atemSwitcher.InputClipReady)
                {
                    InputClipStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Green;
                }
                else
                {
                    InputClipStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                }

                macros = _atemSwitcher.MacroNameList;
            }
            else
            {
                AtemApiStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                Input1StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                Input2StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                InputMP1StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                InputMP2StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                InputClipStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
            }
            SetPlaybackReadinessLedColour();

            // Fill the macro combo boxes with the available macros...
            RunMacroName.Items.Clear();
            RunMacroName.Items.Add("(none)");
            WhenDoneMacroName.Items.Clear();
            WhenDoneMacroName.Items.Add("(none)");
            foreach (var item in macros)
            {
                RunMacroName.Items.Add(item);
                WhenDoneMacroName.Items.Add(item);
            }
            RunMacroName.SelectedIndex = 0;
            WhenDoneMacroName.SelectedIndex = 0;
        }

        private void RunButton_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                if (LoadedPlayList.CurrentTrack.OnRunRollClip)
                {
                    // Start a countdown timer so we can track video progress.
                    _heartbeat.Start();

                    // Start the video playback.
                    _videoViewport.PlayVideoFile(LoadedPlayList.CurrentTrack);
                }
                if (LoadedPlayList.CurrentTrack.OnRunTakeClip)
                {
                    // Prepare to switch the video for the clip to the program source.
                    // Figure out how long to wait...
                    _TimeToTakeTheClip = DateTime.Now.AddMilliseconds(_spoolUpDelayInMilliseconds);
                    _spoolup.Start();
                }
                if (LoadedPlayList.CurrentTrack.OnRunExecuteMacro)
                {
                    _atemSwitcher.RunMacro(LoadedPlayList.CurrentTrack.OnRunMacroName);
                }
            }
            
            // Update the display...
            UpdatePlaybackDisplay();

            // Show what's next
            UpdatePreviewViewer();
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Reload settings.
                LoadSettings();

                // Re-establish the connection to the ATEM.
                ConnectToAtem();

                UpdatePlaybackDisplay();

                SetPlaybackReadinessLedColour();
            }
            catch (Exception ex)
            {
                // Swallow the error;
                System.Diagnostics.Debug.WriteLine(ex.ToString());
            }
        }

        private void FromTheTopButton_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                LoadedPlayList.SetCurrentTrack(1);
                UpdatePlaybackDisplay();
            }
        }

        private void UpdatePlaybackDisplay()
        {
            if (!_initializing && LoadedPlayList.IsNotEmpty)
            {
                CurrentContentFilespecLabel.Text = LoadedPlayList.CurrentTrack.Name;
                CurrentContentDurationLabel.Content = "Duration: " + TimeFromSeconds(LoadedPlayList.CurrentTrack.LengthInSeconds)
                    + " [" + LoadedPlayList.CurrentTrack.Sequence.ToString() + " of " + LoadedPlayList.Tracks.Count.ToString() + "]"
                    + " " + LoadedPlayList.CurrentTrack.OnRunCaption; //// + " " + LoadedPlayList.CurrentTrack.WhenDoneMacroCaption;
                CurrentRemainingLabel.Content = TimeFromSeconds(_videoViewport.SecondsRemaining);
                WhenDoneMacroCaption.Text = LoadedPlayList.CurrentTrack.WhenDoneMacroCaption;

                _displayUpdating = true;
                switch (LoadedPlayList.CurrentTrack.WhenDone)
                {
                    case PlaylistItem.WhenDoneAction.Take1Preview2:
                        NextTake1Option.IsChecked = true;
                        break;
                    case PlaylistItem.WhenDoneAction.Take2Preview1:
                        NextTake2Option.IsChecked = true;
                        break;
                    case PlaylistItem.WhenDoneAction.TakeMP1Preview1:
                        TakeMP1Option.IsChecked = true;
                        break;
                    case PlaylistItem.WhenDoneAction.TakeMP2Preview1:
                        TakeMP2Option.IsChecked = true;
                        break;
                    case PlaylistItem.WhenDoneAction.RunNextClip:
                        NextClipOption.IsChecked = true;
                        break;
                    case PlaylistItem.WhenDoneAction.NoAction:
                        NextNoActionOption.IsChecked = true;
                        break;
                    default:
                        break;
                }
                _displayUpdating = false;

                UpdatePreviewViewer();

                if (LoadedPlayList.SubsequentTrack != null)
                {
                    NextContentFilespecLabel.Text = LoadedPlayList.SubsequentTrack.Name;
                    NextContentDurationLabel.Content = "Duration: " + TimeFromSeconds(LoadedPlayList.SubsequentTrack.LengthInSeconds)
                    + " [" + LoadedPlayList.SubsequentTrack.Sequence.ToString() + " of " + LoadedPlayList.Tracks.Count.ToString() + "]";
                }
                else
                {
                    NextContentFilespecLabel.Text = "(End of Playlist)";
                    NextContentDurationLabel.Content = "Sit back and relax!";
                }

                if (_videoViewport.IsVideoPlaying)
                {
                    GridCurrentRemaining.Visibility = System.Windows.Visibility.Visible;
                    CurrentContentStatusLabel.Content = "Playing:";
                    CurrentContentStatusLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.PlayingMainBrush);
                    BorderCurrentClip.Background = AppResources.DefinedColour(AppResources.StaticResource.PlayingBackgroundBrush);
                    BorderCurrentClip.BorderBrush = AppResources.DefinedColour(AppResources.StaticResource.PlayingBackgroundBorderBrush);
                }
                else
                {
                    GridCurrentRemaining.Visibility = System.Windows.Visibility.Hidden;
                    CurrentContentStatusLabel.Content = "Cued:";
                    CurrentContentStatusLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.CuedMainBrush);
                    BorderCurrentClip.Background = AppResources.DefinedColour(AppResources.StaticResource.CuedBackgroundBrush);
                    BorderCurrentClip.BorderBrush = AppResources.DefinedColour(AppResources.StaticResource.CuedBackgroundBorderBrush);
                    // Note: when a video is playing, the following two settings are handled in the Heartbeat_Tick() method...
                    BorderCurrentTimeRemaining.Background = AppResources.DefinedColour(AppResources.StaticResource.CountdownNormalBackgroundBrush);
                    BorderCurrentTimeRemaining.BorderBrush = AppResources.DefinedColour(AppResources.StaticResource.CountdownNormalBackgroundBorderBrush);
                }
            }
            else
            {
                // Handle the UI for the edge case of zero clips in the playlist.
                // But make sure we haven't gotten here too soon.
                if (CurrentContentStatusLabel != null)
                {
                    CurrentContentStatusLabel.Content = "NOTE:";
                    CurrentContentFilespecLabel.Text = "The Playlist is Empty";
                    CurrentContentDurationLabel.Content = "Add files to the Playlist.";
                    NextContentFilespecLabel.Text = string.Empty;
                    NextContentDurationLabel.Content = string.Empty;
                    GridCurrentRemaining.Visibility = System.Windows.Visibility.Hidden;
                    NextContentFilespecLabel.Text = string.Empty;
                    RunButton.IsEnabled = false;
                    StopButton.IsEnabled = false;

                    UpdatePreviewViewer();
                }
            }
            SetCmdStatus();
        }

        private void RunEndOfClipAction()
        {
            if (LoadedPlayList.CurrentTrack.WhenDoneExecuteMacro)
            {
                _atemSwitcher.RunMacro(LoadedPlayList.CurrentTrack.WhenDoneMacroName);
            }
            if ((bool)NextNoActionOption.IsChecked)
            {
                // Take no further action
            }
            else
            {
                // Increment the current clip index or reset to the beginning if the last clip has been played.
                LoadedPlayList.NextTrack(true);

                if ((bool)NextTake1Option.IsChecked)
                {
                    // Take 1, Preview 2 on ATEM
                    _atemSwitcher.Take1Preview2();
                }
                else if ((bool)NextTake2Option.IsChecked)
                {
                    // Take 2, Preview 1 on ATEM
                    _atemSwitcher.Take2Preview1();
                }
                else if ((bool)TakeMP1Option.IsChecked)
                {
                    // Take MP1, Preview 1 on ATEM
                    _atemSwitcher.TakeMP1Preview1();
                }
                else if ((bool)TakeMP2Option.IsChecked)
                {
                    // Take MP2, Preview 1 on ATEM
                    _atemSwitcher.TakeMP2Preview1();
                }
                else if ((bool)NextClipOption.IsChecked)
                {
                    // Just start the next clip right now...
                    RunButton_Click(this, new RoutedEventArgs());
                }
            }
        }

        /// <summary>
        /// Formats a display time remaining in a countdown according to the scale of the amount of time
        /// </summary>
        /// <param name="seconds">Total seconds left in the countdown</param>
        /// <returns>A time in h:mm:ss or m:ss format as appropriate</returns>
        private static string TimeFromSeconds(int seconds)
        {
            string result;
            TimeSpan ts = TimeSpan.FromSeconds((double)seconds);
            if (ts.TotalHours > 1)
            {
                result = ts.ToString(@"h\:mm\:ss");

            }
            else
            {
                result = ts.ToString(@"m\:ss");
            }
            return result;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            LoadSettings();

            // Restore window positions and sizes if that is the current setting
            if (LocalConfiguration.Settings.RestoreWindowPositionAtStart)
            {
                this.Top = LocalConfiguration.Settings.MainWindowTop;
                this.Left = LocalConfiguration.Settings.MainWindowLeft;
                this.Height = LocalConfiguration.Settings.MainWindowHeight;
                // Main Window width is constrained so no need to meddle with this.

                // Adjust the size and location of the Viewer window
                if (LocalConfiguration.Settings.ViewerWindowState != WindowState.Minimized)
                {
                    _videoViewport.WindowState = LocalConfiguration.Settings.ViewerWindowState;
                }
                else
                {
                    // If the viewer window was put away minimized (i.e. hide when idle) it should be restored to start
                    _videoViewport.WindowState = WindowState.Normal;
                }
                _videoViewport.Top = LocalConfiguration.Settings.ViewerWindowTop;
                _videoViewport.Left = LocalConfiguration.Settings.ViewerWindowLeft;
                _videoViewport.Width = Math.Max(LocalConfiguration.Settings.ViewerWindowWidth,300);     // Impose a minimum
                _videoViewport.Height = Math.Max(LocalConfiguration.Settings.ViewerWindowHeight,169);   // Roughly 16:9

                // Adjust the size and location of the PreviewViewer, if it's being used.
                if (LocalConfiguration.Settings.UsePreviewWindow)
                {
                    _previewViewport.WindowState = LocalConfiguration.Settings.PreviewWindowState;
                    _previewViewport.Top = LocalConfiguration.Settings.PreviewWindowTop;
                    _previewViewport.Left = LocalConfiguration.Settings.PreviewWindowLeft;
                    _previewViewport.Height = LocalConfiguration.Settings.PreviewWindowHeight;
                    _previewViewport.Width = LocalConfiguration.Settings.PreviewWindowWidth;
                }
            }

            // Show the current application version number and copyright notice.
            string copyrightNotice = string.Empty;
            var attribs = Assembly.GetEntryAssembly().GetCustomAttributes(typeof(AssemblyCopyrightAttribute), false);
            if (attribs.Length > 0)
            {
                copyrightNotice = ((AssemblyCopyrightAttribute)attribs[0]).Copyright;
            }
            AppVersionTextBlock.Text = "Version: " 
                + Assembly.GetExecutingAssembly().GetName().Version.ToString()
                + "  "
                + copyrightNotice;

            // Load the most recent playlist, if appropriate...
            if (LocalConfiguration.Settings.LoadMruPlaylistAtStart 
                && LocalConfiguration.Settings.MruPlaylistFilespec != null 
                && LocalConfiguration.Settings.MruPlaylistFilespec.Length > 0)
            {
                OpenPlaylistFromFile(LocalConfiguration.Settings.MruPlaylistFilespec);
            }

            // Do an initial set of the display while async tasks percolate...
            UpdatePlaybackDisplay();
            SetPlaybackReadinessLedColour();

            // Load the current options into the Options tab...
            ShowOptions();

            // Connect to the ATEM Switcher...
            ConnectToAtem();

            // Update the current results of the playback display...
            UpdatePlaybackDisplay();
        }

        private void ShowOptions()
        {
            AtemIpAddressTextBox.Text = LocalConfiguration.Settings.AtemIpAddress;
            AtemInput1NameTextBox.Text = LocalConfiguration.Settings.Input1Name;
            AtemInput2NameTextBox.Text = LocalConfiguration.Settings.Input2Name;
            AtemInputMP1NameTextBox.Text = LocalConfiguration.Settings.InputMP1Name;
            AtemInputMP2NameTextBox.Text = LocalConfiguration.Settings.InputMP2Name;
            AtemInputClipNameTextBox.Text = LocalConfiguration.Settings.InputClipName;
            AtemSpoolupDelayTextBox.Text = LocalConfiguration.Settings.SpoolupDelay.ToString(_singleDecimalFormat);
            CountdownWarningTextBox.Text = LocalConfiguration.Settings.CountdownWarning.ToString();
            CueNextVideoCheckbox.IsChecked = LocalConfiguration.Settings.CueNextVideo;
            UsePreviewWindow.IsChecked = LocalConfiguration.Settings.UsePreviewWindow;
            PreviewerShowStatus.IsChecked = LocalConfiguration.Settings.PreviewShowStatus;
            PreviewerShowFile.IsChecked = LocalConfiguration.Settings.PreviewShowFile;
            PreviewerShowDetails.IsChecked = LocalConfiguration.Settings.PreviewShowDetails;
            AutoLoadLastPlaylistCheckbox.IsChecked = LocalConfiguration.Settings.LoadMruPlaylistAtStart;
            RestoreWindowPositionOnStartupCheckbox.IsChecked = LocalConfiguration.Settings.RestoreWindowPositionAtStart;
        }

        private void Heartbeat_Tick(object sender, EventArgs e)
        {
            if (_videoViewport.IsVideoPlaying)
            {
                _playbackStarted = true;

                // Especially at the start, the display may not have flipped to playing mode.
                // Check to see if it has, and if not, give it a nudge...
                if (GridCurrentRemaining.Visibility != System.Windows.Visibility.Visible)
                {
                    UpdatePlaybackDisplay();
                }

                // Show the time remaining in the current video appropriately...
                int secondsToGo = _videoViewport.SecondsRemaining;
                CurrentRemainingLabel.Content = TimeFromSeconds(secondsToGo);

                if (secondsToGo > LocalConfiguration.Settings.CountdownWarning)
                {
                    CurrentRemainingLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);
                    CurrentRemainingCaptionLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);
                    BorderCurrentTimeRemaining.Background = AppResources.DefinedColour(AppResources.StaticResource.CountdownNormalBackgroundBrush);
                    BorderCurrentTimeRemaining.BorderBrush = AppResources.DefinedColour(AppResources.StaticResource.CountdownNormalBackgroundBorderBrush);
                }
                else
                {
                    CurrentRemainingLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.CountdownWarningBrush);
                    CurrentRemainingCaptionLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.CountdownWarningBrush);
                    BorderCurrentTimeRemaining.Background = AppResources.DefinedColour(AppResources.StaticResource.CountdownWarningBackgroundBrush);
                    BorderCurrentTimeRemaining.BorderBrush = AppResources.DefinedColour(AppResources.StaticResource.CountdownWarningBackgroundBorderBrush);
                }
            }
            else
            {
                if (_playbackStarted)
                {
                    CurrentRemainingLabel.Content = "0:00";
                    _heartbeat.Stop();
                    _playbackStarted = false;
                   
                    CurrentRemainingLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);
                    CurrentRemainingCaptionLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);

                    // Make a note about whether to clear the current video after the When Done action is completed.
                    bool clearTheVideo = LoadedPlayList.CurrentTrack.WhenDone != PlaylistItem.WhenDoneAction.RunNextClip;

                    // Do what is needed for the end of this clip...
                    RunEndOfClipAction();

                    if (clearTheVideo)
                    {
                        // Clear the media from play mode to avoid confusion
                        _videoViewport.StopVideoPlayback();
                    }

                    UpdatePlaybackDisplay();
                    UpdatePreviewViewer();
                }
            }
        }

        private void ApplyOptionsButton_Click(object sender, RoutedEventArgs e)
        {
            bool atemReconnectRequired = false;     // Or at least the API object needs to be re-initialized.
            bool anySettingChanged = false;

            if (AtemIpAddressTextBox.Text != LocalConfiguration.Settings.AtemIpAddress)
            {
                LocalConfiguration.Settings.AtemIpAddress = AtemIpAddressTextBox.Text;
                atemReconnectRequired = true;
            }
            if (AtemInput1NameTextBox.Text != LocalConfiguration.Settings.Input1Name)
            {
                LocalConfiguration.Settings.Input1Name = AtemInput1NameTextBox.Text;
                atemReconnectRequired = true;
            }
            if (AtemInput2NameTextBox.Text != LocalConfiguration.Settings.Input2Name)
            {
                LocalConfiguration.Settings.Input2Name = AtemInput2NameTextBox.Text;
                atemReconnectRequired = true;
            }
            if (AtemInputClipNameTextBox.Text != LocalConfiguration.Settings.InputClipName)
            {
                LocalConfiguration.Settings.InputClipName = AtemInputClipNameTextBox.Text;
                atemReconnectRequired = true;
            }
            if (AtemSpoolupDelayTextBox.Text != LocalConfiguration.Settings.SpoolupDelay.ToString(_singleDecimalFormat))
            {
                if (double.TryParse(AtemSpoolupDelayTextBox.Text, out double atemSpoolUpDelay))
                {
                    LocalConfiguration.Settings.SpoolupDelay = atemSpoolUpDelay;
                }
                anySettingChanged = true;
            }

            if (CountdownWarningTextBox.Text != LocalConfiguration.Settings.CountdownWarning.ToString())
            {
                if (int.TryParse(CountdownWarningTextBox.Text, out int countdownWarning))
                {
                    LocalConfiguration.Settings.CountdownWarning = countdownWarning;
                }
                anySettingChanged = true;
            }

            if (CueNextVideoCheckbox.IsChecked != LocalConfiguration.Settings.CueNextVideo)
            {
                LocalConfiguration.Settings.CueNextVideo = (bool)CueNextVideoCheckbox.IsChecked;
                anySettingChanged = true;
            }

            if (UsePreviewWindow.IsChecked != LocalConfiguration.Settings.UsePreviewWindow)
            {
                LocalConfiguration.Settings.UsePreviewWindow = (bool)UsePreviewWindow.IsChecked;
                anySettingChanged = true;
            }

            if (PreviewerShowStatus.IsChecked != LocalConfiguration.Settings.PreviewShowStatus)
            {
                LocalConfiguration.Settings.PreviewShowStatus = (bool)PreviewerShowStatus.IsChecked;
                anySettingChanged = true;
            }

            if (PreviewerShowFile.IsChecked != LocalConfiguration.Settings.PreviewShowFile)
            {
                LocalConfiguration.Settings.PreviewShowFile = (bool)PreviewerShowFile.IsChecked;
                anySettingChanged = true;
            }

            if (PreviewerShowDetails.IsChecked != LocalConfiguration.Settings.PreviewShowDetails)
            {
                LocalConfiguration.Settings.PreviewShowDetails = (bool)PreviewerShowDetails.IsChecked;
                anySettingChanged = true;
            }

            if (AutoLoadLastPlaylistCheckbox.IsChecked != LocalConfiguration.Settings.LoadMruPlaylistAtStart)
            {
                LocalConfiguration.Settings.LoadMruPlaylistAtStart = (bool)AutoLoadLastPlaylistCheckbox.IsChecked;
                anySettingChanged = true;
            }

            if (RestoreWindowPositionOnStartupCheckbox.IsChecked != LocalConfiguration.Settings.RestoreWindowPositionAtStart)
            {
                LocalConfiguration.Settings.RestoreWindowPositionAtStart = (bool)RestoreWindowPositionOnStartupCheckbox.IsChecked;
                anySettingChanged = true;
            }

            // TODO: FLESH OUT THE SAVING OF WINDOW POSITION CHANGES
            // THIS MIGHT NEED TO HAPPEN IN A SEPARATE SUB SINCE DON'T WANT TO FORCE SAVE OF OTHER SETTINGS

            if (anySettingChanged || atemReconnectRequired)
            {
                // Save settings changes...
                LocalConfiguration.Save();

                // Reconnect to APIs if required...
                if (atemReconnectRequired)
                {
                    ConnectToAtem();
                }
            }
        }
        
        private void SetPlaybackReadinessLedColour()
        {
            // Assume the worst and test for the best...
            LightEmittingDiode.ColourOptions statusColour = LightEmittingDiode.ColourOptions.Red;
            if (_atemSwitcher != null
                && _atemSwitcher.IsReady 
                && _atemSwitcher.InputClipReady
                && LoadedPlayList.IsNotEmpty
                )
            {
                statusColour = LightEmittingDiode.ColourOptions.Yellow;
                if (_atemSwitcher.Input1Ready
                    && _atemSwitcher.Input2Ready
                    && _atemSwitcher.InputMP1Ready
                    && _atemSwitcher.InputMP2Ready
                    && !LoadedPlayList.HasLoadProblems
                   )
                {
                    statusColour = LightEmittingDiode.ColourOptions.Green;
                }
            }

            PlayListStatusLed.SelectedColour = statusColour;
        }

        private void PlayListPrevious_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList != null && LoadedPlayList.CurrentTrack != null)
            {
                if (LoadedPlayList.CurrentTrack.Sequence > 1)
                {
                    LoadedPlayList.PreviousTrack();
                }
            }
            RefreshPlaylistDisplay();
            UpdatePlaybackDisplay();
        }

        private void PlayListNext_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList != null && LoadedPlayList.CurrentTrack != null)
            {
                if (LoadedPlayList.CurrentTrack.Sequence < LoadedPlayList.Tracks.Count)
                {
                    LoadedPlayList.NextTrack();
                }
            }
            RefreshPlaylistDisplay();
            UpdatePlaybackDisplay();
        }

        private void ShowFullScreenViewer_Checked(object sender, RoutedEventArgs e)
        {
            _videoViewport.SetViewerMode(Viewer.ViewerMode.Fullscreen);
            // Force a reset of the hide when idle setting.
            HideScreenViewerWhileIdle.IsChecked = false;
        }

        private void ShowFullScreenViewer_Unchecked(object sender, RoutedEventArgs e)
        {
            _videoViewport.SetViewerMode(Viewer.ViewerMode.Normal);
            // Force a reset of the hide when idle setting.
            HideScreenViewerWhileIdle.IsChecked = false;
        }

        private void PlaylistMenuOpenButton_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dlg = new()
            {
                AddExtension = true,
                CheckFileExists = true,
                CheckPathExists = true,
                DefaultExt = ".crplay",
                Filter = "ClipRunner Playlist Files|*.crplay|All Files|*.*",
                Multiselect = false,
                Title = "Clip Runner - Open Playlist"
            };
            if ((bool)dlg.ShowDialog())
            {
                OpenPlaylistFromFile(dlg.FileName);
            }
            UpdatePlaybackDisplay();

        }

        private void OpenPlaylistFromFile(string playlistFileSpec)
        {
            // Make sure the file is really there...
            if (File.Exists(playlistFileSpec))
            {
                PlaylistFilespec = playlistFileSpec;
                LoadedPlayList = XmlFileHandler.ReadFromXmlFile<Playlist>(PlaylistFilespec);
                LoadedPlayList.CurrentItemChangedEvent += LoadedPlayList_CurrentItemChangedEvent;
                using (new WaitCursor())
                {
                    // When opening a playlist file, double check that all the files are actually there.
                    if (!LoadedPlayList.RebaseTracksOnOpenFromPersistedPlaylist(PlaylistFilespec))
                    {
                        // Something went wrong.  It's not easy to untangle automatically, so just let the user know.
                        var gar = MessageBox.Show(this,
                            "Problem loading the playlist:" + LoadedPlayList.PlaylistLoadProblems,
                            "ClipRunner",
                            MessageBoxButton.OK,
                            MessageBoxImage.Exclamation);
                    }

                    // Make a note of the playlist filespec for the MRU setting...
                    LocalConfiguration.Settings.MruPlaylistFilespec = PlaylistFilespec;
                    LocalConfiguration.Save();
                }
                if (LoadedPlayList.IsNotEmpty)
                {
                    LoadedPlayList.SetCurrentTrack(1);
                    PlaylistItems.SelectedIndex = 0;
                }
                SetMainWindowTitle();
                RefreshPlaylistDisplay();
            }
            else
            {
                if (LocalConfiguration.Settings.MruPlaylistFilespec.Length > 0)
                {
                    // Whatever it was, it's gone now...
                    LocalConfiguration.Settings.MruPlaylistFilespec = string.Empty;
                    LocalConfiguration.Save();
                }
            }
        }

        private void SetMainWindowTitle()
        {
            string title = "ClipRunner";
            if (LoadedPlayList is not null && LoadedPlayList.Name.Length>0)
            {
                title += " - " + LoadedPlayList.Name;
            }
            this.Title = title;
        }

        private void PlaylistNewButton_Click(object sender, RoutedEventArgs e)
        {
            LoadedPlayList = new Playlist();
            LoadedPlayList.CurrentItemChangedEvent += LoadedPlayList_CurrentItemChangedEvent;
            _videoViewport.CueVideoFile(null);

            // Reset the MRU playlist
            LocalConfiguration.Settings.MruPlaylistFilespec = string.Empty;
            LocalConfiguration.Save();

            PlaylistFilespec = string.Empty;
            RefreshPlaylistDisplay();
            UpdatePlaybackDisplay();
            SetMainWindowTitle();

        }

        private void PlaylistSaveButton_Click(object sender, RoutedEventArgs e)
        {
            bool readyToSave = true;

            if (PlaylistFilespec.Length == 0)
            {
                // It's really save as...
                readyToSave = AskForPlaylistFilespec();
            }
            if (readyToSave)
            {
                SavePlaylistToFile();
            }
            SetCmdStatus();
        }

        private void PlaylistSaveAsButton_Click(object sender, RoutedEventArgs e)
        {
            if (AskForPlaylistFilespec())
            {
                SavePlaylistToFile();
            }
            SetCmdStatus();
        }

        private bool AskForPlaylistFilespec()
        {
            // If the playlist has no name yet, then give it a default based on the description, if any...
            string defaultFilename = PlaylistFilespec;
            if (PlaylistFilespec.Length == 0 && PlaylistNameTextBox.Text.Trim().Length > 0)
            {
                // Replace any illegal filename characters with an underscore.
                defaultFilename = string.Join("_", PlaylistNameTextBox.Text.Trim().Split(System.IO.Path.GetInvalidFileNameChars()));
            }
            Microsoft.Win32.SaveFileDialog dlg = new()
            {
                CheckPathExists = true,
                DefaultExt = ".crplay",
                FileName = defaultFilename,
                Filter = "ClipRunner Playlist Files|*.crplay|All Files|*.*",
                AddExtension = true,
                OverwritePrompt = true,
                Title = "Clip Runner - Save Playlist As..."
            };

            bool result = (bool)dlg.ShowDialog();
            if (result)
            {
                PlaylistFilespec = dlg.FileName;

                // Make a note of the new playlist filespec for the MRU setting...
                LocalConfiguration.Settings.MruPlaylistFilespec = PlaylistFilespec;
                LocalConfiguration.Save();
            }
            else
            {
                PlaylistFilespec = string.Empty;
            }
            return result;
        }

        private void SavePlaylistToFile()
        {
            if (PlaylistFilespec.Length > 0)
            {
                // Make a note of what the full filespec is so that the playlist can be re-based when deserialized.
                LoadedPlayList.LastSavedFilespec = PlaylistFilespec;

                // If the playlist has no description, then default it to the base name of the file.
                if (LoadedPlayList.Name == null || LoadedPlayList.Name.Length == 0)
                {
                    string baseFileName = System.IO.Path.GetFileNameWithoutExtension(PlaylistFilespec);
                    LoadedPlayList.Name = baseFileName;
                    PlaylistNameTextBox.Text = LoadedPlayList.Name;
                }

                // Save the playlist file
                XmlFileHandler.WriteToXmlFile<Playlist>(PlaylistFilespec, LoadedPlayList);
            }
        }

        private void PlaylistAddVideoButton_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dlg = new()
            {
                CheckFileExists = true,
                CheckPathExists = true,
                Multiselect = true,
                Title = "Clip Runner - Add video clip(s)"
            };
            if ((bool)dlg.ShowDialog())
            {
                using (new WaitCursor())
                {
                    int count = 0;

                    // Load each one...
                    foreach (var filespec in dlg.FileNames)
                    {
                        if (dlg.FileNames.Length == 1)
                        {
                            FileLoadingLabel.Content = "Loading file...";
                            FileLoadingLabel.Refresh();
                        }
                        else
                        {
                            count++;
                            FileLoadingLabel.Content = "Loading file " + count.ToString() + " of " + dlg.FileNames.Length.ToString() + "...";
                            FileLoadingLabel.Refresh();
                        }
                        LoadedPlayList.AppendTrack(filespec);
                    }
                    FileLoadingLabel.Content = string.Empty;
                }
            }

            // Show and then pick the just-added track
            RefreshPlaylistDisplay();
            PlaylistItems.SelectedIndex = PlaylistItems.Items.Count - 1;
            UpdatePlaybackDisplay();
        }

        private void PlaylistRemoveVideoButton_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.CurrentTrack != null)
            {
                int trackToBeSelected = LoadedPlayList.CurrentTrack.Sequence;
                LoadedPlayList.RemoveCurrentTrack();
                
                if (trackToBeSelected > LoadedPlayList.Tracks.Count)
                {
                    trackToBeSelected = LoadedPlayList.Tracks.Count;
                }

                // Restore the selection to the last track, if there is one.
                if (trackToBeSelected > 0)
                {
                    PlaylistItems.SelectedItem = PlaylistItems.Items[trackToBeSelected - 1];
                }

                RefreshPlaylistDisplay();
            }
        }

        private void PlaylistSequenceEarlierButton_Click(object sender, RoutedEventArgs e)
        {
            LoadedPlayList.MoveCurrentTrackUp();
            // Fix the sequence textbox...
            PlaylistItemSequenceTextBox.Text = LoadedPlayList.CurrentTrack.Sequence.ToString();

            RefreshPlaylistDisplay();
        }

        private void PlaylistSequenceLaterButton_Click(object sender, RoutedEventArgs e)
        {
            LoadedPlayList.MoveCurrentTrackDown();
            // Fix the sequence textbox...
            PlaylistItemSequenceTextBox.Text = LoadedPlayList.CurrentTrack.Sequence.ToString();

            RefreshPlaylistDisplay();
        }

        private void ListView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            // Adjust the width of the file spec column to fit the available width.
            System.Windows.Controls.ListView lvw = sender as System.Windows.Controls.ListView;
            System.Windows.Controls.GridView gvw = lvw.View as System.Windows.Controls.GridView;
            // Columns are: Sequence | File Name | When Done (want to adjust the middle one)
            var unavailableWidth = gvw.Columns[0].Width + gvw.Columns[2].Width + SystemParameters.VerticalScrollBarWidth;
            // Reduce this by an arbitrary amount so when the vertical scrollbar pops up it doesn't
            // force the the horizontal scrollbar to show up, making everything less readable/usable.
            gvw.Columns[1].Width = lvw.ActualWidth - unavailableWidth - 12;
        }

        private void RefreshPlaylistDisplay()
        {
            PlaylistNameTextBox.Text = LoadedPlayList.Name;
            PlaylistItems.ItemsSource = LoadedPlayList.Tracks;
            PlaylistItems.Items.Refresh();
            SetPlaybackReadinessLedColour();
            SetCmdStatus();
        }

        private void PlaylistItems_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            int selectedTrackSequence = PlaylistItems.SelectedIndex + 1;

            if (selectedTrackSequence > 0)
            {
                LoadedPlayList.SetCurrentTrack(selectedTrackSequence);

                if (LoadedPlayList.CurrentTrack != null)
                {
                    PlaylistItemSequenceTextBox.Text = LoadedPlayList.CurrentTrack.Sequence.ToString();
                    VideoFileTextBox.Text = LoadedPlayList.CurrentTrack.Name;
                    switch (LoadedPlayList.CurrentTrack.WhenDone)
                    {
                        case PlaylistItem.WhenDoneAction.Take1Preview2:
                            PlaylistItemWhenDoneTake1.IsChecked = true;
                            break;
                        case PlaylistItem.WhenDoneAction.Take2Preview1:
                            PlaylistItemWhenDoneTake2.IsChecked = true;
                            break;
                        case PlaylistItem.WhenDoneAction.TakeMP1Preview1:
                            PlaylistItemWhenDoneTakeMP1.IsChecked = true;
                            break;
                        case PlaylistItem.WhenDoneAction.TakeMP2Preview1:
                            PlaylistItemWhenDoneTakeMP2.IsChecked = true;
                            break;
                        case PlaylistItem.WhenDoneAction.RunNextClip:
                            PlaylistItemWhenDoneNext.IsChecked = true;
                            break;
                        case PlaylistItem.WhenDoneAction.NoAction:
                            PlaylistItemWhenDoneNoAction.IsChecked = true;
                            break;
                        default:
                            break;
                    }
                    // Cue the video if the settings say so or if the box was checked but the settings not applied
                    if (LocalConfiguration.Settings.CueNextVideo || (bool)CueNextVideoCheckbox.IsChecked)
                    {
                        // Cue the video.
                        _videoViewport.CueVideoFile(LoadedPlayList.CurrentTrack);
                    }
                    else
                    {
                        // Clear any preview.
                        _videoViewport.CueVideoFile(null);
                    }

                    AutoStartCuedClip.IsChecked = LoadedPlayList.CurrentTrack.WhenCuedStartOnClock;
                    AutoStartTimeOfDay.Text = LoadedPlayList.CurrentTrack.CuedStartTime;
                    RunActionRollClip.IsChecked = LoadedPlayList.CurrentTrack.OnRunRollClip;
                    RunActionTakeClip.IsChecked = LoadedPlayList.CurrentTrack.OnRunTakeClip;
                    if (LoadedPlayList.CurrentTrack.Run == PlaylistItem.RunAction.Normal)
                    {
                        RunActionNormal.IsChecked = true;
                        RunActionMacro.IsChecked = false;
                    }
                    else
                    {
                        RunActionCustom.IsChecked = true;
                        RunActionMacro.IsChecked = RunMacroName.SelectedIndex > 0;
                    }
                    RunActionMacro.IsChecked = LoadedPlayList.CurrentTrack.OnRunExecuteMacro;
                    if (RunMacroName.Items.Contains(LoadedPlayList.CurrentTrack.OnRunMacroName))
                    {
                        RunMacroName.SelectedItem = LoadedPlayList.CurrentTrack.OnRunMacroName;
                    }
                    else
                    {
                        RunMacroName.SelectedIndex = 0;
                    }
                    WhenDoneMacro.IsChecked = LoadedPlayList.CurrentTrack.WhenDoneExecuteMacro;
                    if (WhenDoneMacroName.Items.Contains(LoadedPlayList.CurrentTrack.WhenDoneMacroName))
                    {
                        WhenDoneMacroName.SelectedItem = LoadedPlayList.CurrentTrack.WhenDoneMacroName;
                    }
                    else
                    {
                        WhenDoneMacroName.SelectedIndex = 0;
                    }

                    if (File.Exists(LoadedPlayList.CurrentTrack.PreviewFile))
                    {
                        ThumbnailWarningMessage.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        ThumbnailWarningMessage.Visibility = Visibility.Visible;
                    }
                }
                else
                {
                    PlaylistItemSequenceTextBox.Text = string.Empty;
                    VideoFileTextBox.Text = string.Empty;
                    PlaylistItemWhenDoneTake1.IsChecked = true;
                    ThumbnailWarningMessage.Visibility = Visibility.Collapsed;

                    _videoViewport.CueVideoFile(null);
                }
            }
            else
            {
                PlaylistItemSequenceTextBox.Text = string.Empty;
                VideoFileTextBox.Text = string.Empty;
                PlaylistItemWhenDoneTake1.IsChecked = true;
                RunActionNormal.IsChecked = true;
                RunActionNormal.IsEnabled = false;
                RunActionCustom.IsEnabled = false;
                AutoStartCuedClip.IsChecked = false;
                AutoStartCuedClip.IsEnabled = false;
                RunActionRollClip.IsChecked = true;
                RunActionRollClip.IsEnabled = false;
                AutoStartTimeOfDay.Text = "00:00:00";
                AutoStartTimeOfDay.IsEnabled = false;
                AutoStartTimeOfDay.IsReadOnly = true;
                RunActionTakeClip.IsChecked = true;
                RunActionTakeClip.IsEnabled = false;
                RunActionMacro.IsChecked = false;
                RunActionMacro.IsEnabled = false;
                RunMacroName.IsEnabled = false;
                RunMacroName.SelectedIndex = 0;
                WhenDoneMacro.IsChecked = false;
                WhenDoneMacro.IsEnabled = false;
                WhenDoneMacroName.IsEnabled = false;
                WhenDoneMacroName.SelectedIndex = 0;
                _videoViewport.CueVideoFile(null);
                ThumbnailWarningMessage.Visibility = Visibility.Collapsed;

            }

            // Update the preview accordingly.
            UpdatePreviewViewer();

            SetCmdStatus();
        }

        private void PlaylistItemWhenDoneTake1_Checked(object sender, RoutedEventArgs e)
        {
            // Since this is the default we need to make sure that there is something there before referencing it.
            if (LoadedPlayList != null && LoadedPlayList.IsNotEmpty)
            {
                PlaylistItemWhenDoneChanged(PlaylistItem.WhenDoneAction.Take1Preview2);
            }
            else
            {
                // Just do this part.
                UpdatePlaybackDisplay();
            }
        }

        private void PlaylistItemWhenDoneTake2_Checked(object sender, RoutedEventArgs e)
        {
            PlaylistItemWhenDoneChanged(PlaylistItem.WhenDoneAction.Take2Preview1);
        }

        private void PlaylistItemWhenDoneTakeMP1_Checked(object sender, RoutedEventArgs e)
        {
            PlaylistItemWhenDoneChanged(PlaylistItem.WhenDoneAction.TakeMP1Preview1);
        }

        private void PlaylistItemWhenDoneTakeMP2_Checked(object sender, RoutedEventArgs e)
        {
            PlaylistItemWhenDoneChanged(PlaylistItem.WhenDoneAction.TakeMP2Preview1);
        }

        private void PlaylistItemWhenDoneNext_Click(object sender, RoutedEventArgs e)
        {
            PlaylistItemWhenDoneChanged(PlaylistItem.WhenDoneAction.RunNextClip);
        }

        private void PlaylistItemWhenDoneNoAction_Checked(object sender, RoutedEventArgs e)
        {
            PlaylistItemWhenDoneChanged(PlaylistItem.WhenDoneAction.NoAction);
        }

        private void PlaylistItemWhenDoneChanged(PlaylistItem.WhenDoneAction newAction)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                LoadedPlayList.CurrentTrack.WhenDone = newAction;
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        /// <summary>
        /// Update command button (and other control) status based on form state.
        /// </summary>
        private void SetCmdStatus()
        {
            bool canSavePlaylist;
            bool canRunVideo;
            bool canRemoveVideo = false;
            bool canRefreshThumbnail = false;
            bool canMoveNext = false;
            bool canMovePrev = false;

            if (!_initializing)
            {
                // You can only save a playlist if there is a file name specified.
                canSavePlaylist = (PlaylistFilespec != null && PlaylistFilespec.Length > 0);

                canRunVideo = !_playbackStarted && LoadedPlayList.IsNotEmpty;

                if (LoadedPlayList != null && LoadedPlayList.CurrentTrack != null)
                {
                    // You can only remove items if there are any and one is selected.
                    canRemoveVideo = PlaylistItems.Items.Count > 0 && PlaylistItems.SelectedIndex >= 0;

                    // Same for refreshing thumbnails.
                    canRefreshThumbnail = canRemoveVideo;

                    // You can move to the next track if there is one.
                    canMoveNext = (LoadedPlayList.SubsequentTrack != null && !_playbackStarted);

                    // You can move to the previous track if there are any and we're not at the start of the list.
                    canMovePrev = (LoadedPlayList.IsNotEmpty
                                   && LoadedPlayList.CurrentTrack.Sequence > 1 && !_playbackStarted);

                    // Run Actions and When Done Macro Action controls are a tangled web...
                    RunActionNormal.IsEnabled = true;
                    RunActionCustom.IsEnabled = true;
                    if (LoadedPlayList.CurrentTrack.Run == PlaylistItem.RunAction.Normal)
                    {
                        RunActionRollClip.IsEnabled = false;
                        RunActionTakeClip.IsEnabled = false;
                        RunActionMacro.IsEnabled = false;
                        AutoStartCuedClip.IsEnabled = false;
                        AutoStartTimeOfDay.IsEnabled = false;
                        AutoStartTimeOfDay.IsReadOnly = true;
                    }
                    else
                    {
                        RunActionRollClip.IsEnabled = true;
                        RunActionTakeClip.IsEnabled = true;
                        RunActionMacro.IsEnabled = true;
                        AutoStartCuedClip.IsEnabled = true;
                        AutoStartTimeOfDay.IsEnabled = (bool)AutoStartCuedClip.IsChecked;
                        AutoStartTimeOfDay.IsReadOnly = !(bool)AutoStartCuedClip.IsChecked;
                   }
                    RunMacroName.IsEnabled = ((bool)RunActionMacro.IsEnabled && (bool)RunActionMacro.IsChecked);
                    WhenDoneMacro.IsEnabled = true;
                    WhenDoneMacroName.IsEnabled = (bool)WhenDoneMacro.IsChecked;
                }
                else
                {
                    RunActionNormal.IsChecked = true;
                    RunActionNormal.IsEnabled = false;
                    RunActionCustom.IsEnabled = false;
                    AutoStartCuedClip.IsEnabled = false;
                    AutoStartTimeOfDay.IsEnabled = false;
                    AutoStartTimeOfDay.IsReadOnly = true;
                    RunActionRollClip.IsChecked = true;
                    RunActionRollClip.IsEnabled = false;
                    RunActionTakeClip.IsChecked = true;
                    RunActionTakeClip.IsEnabled = false;
                    RunActionMacro.IsChecked = false;
                    RunActionMacro.IsEnabled = false;
                    RunMacroName.IsEnabled = false;
                    WhenDoneMacro.IsEnabled = false;
                    WhenDoneMacroName.IsEnabled = false;
                }

                PlaylistRemoveVideoButton.IsEnabled = canRemoveVideo;
                RefreshThumbnailButton.IsEnabled = canRefreshThumbnail;
                PlaylistSaveButton.IsEnabled = canSavePlaylist;
                PlayListNext.IsEnabled = canMoveNext;
                PlayListPrevious.IsEnabled = canMovePrev;
                PlaylistSequenceEarlierButton.IsEnabled = canMovePrev;
                PlaylistSequenceLaterButton.IsEnabled = canMoveNext;
                RunButton.IsEnabled = canRunVideo;
                StopButton.IsEnabled = !RunButton.IsEnabled;

                // Style the RunButton and StopButton appropriately based on their state.
                // When playing, the RUN button is disabled and the STOP button is "playing"
                // When not playing, the STOP button is disabled and the RUN button is "cued"
                if (_playbackStarted)
                {
                    RunButton.Foreground = AppResources.DefinedColour(AppResources.StaticResource.DisabledMainBrush);
                    RunButton.Background = AppResources.DefinedColour(AppResources.StaticResource.DisabledContrastBrush);
                    StopButton.Foreground = AppResources.DefinedColour(AppResources.StaticResource.PlayingContrastBrush);
                    StopButton.Background = AppResources.DefinedColour(AppResources.StaticResource.PlayingMainBrush);
                }
                else
                {
                    RunButton.Foreground = AppResources.DefinedColour(AppResources.StaticResource.CuedContrastBrush);
                    RunButton.Background = AppResources.DefinedColour(AppResources.StaticResource.CuedMainBrush);
                    StopButton.Foreground = AppResources.DefinedColour(AppResources.StaticResource.DisabledMainBrush);
                    StopButton.Background = AppResources.DefinedColour(AppResources.StaticResource.DisabledContrastBrush);
                }
            }
        }

        private void PlaylistNameTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            LoadedPlayList.Name = PlaylistNameTextBox.Text.Trim();
            SetMainWindowTitle();
            SetCmdStatus();
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // Record window positions, if the settings indicate that this is the desired behaviour
            if (RestoreWindowPositionOnStartupCheckbox.IsChecked == true)
            {
                // Save this setting, which may or may not have been APPLY(ed) by the user
                LocalConfiguration.Settings.RestoreWindowPositionAtStart = true;
                // Save the main window location and size
                LocalConfiguration.Settings.MainWindowLeft = this.Left;
                LocalConfiguration.Settings.MainWindowTop = this.Top;
                LocalConfiguration.Settings.MainWindowHeight = this.Height;
                // Note: Main window width is constrained, so no need to track this.

                // Save the preview viewer window location and size, if it's being shown
                if (LocalConfiguration.Settings.UsePreviewWindow)
                {
                    LocalConfiguration.Settings.PreviewWindowLeft = _previewViewport.Left;
                    LocalConfiguration.Settings.PreviewWindowTop = _previewViewport.Top;
                    LocalConfiguration.Settings.PreviewWindowHeight = _previewViewport.Height;
                    LocalConfiguration.Settings.PreviewWindowWidth = _previewViewport.Width;
                    LocalConfiguration.Settings.PreviewWindowState = _previewViewport.WindowState;
                }

                // Save the clip viewer window location and size
                LocalConfiguration.Settings.ViewerWindowLeft = _videoViewport.Left;
                LocalConfiguration.Settings.ViewerWindowTop = _videoViewport.Top;
                LocalConfiguration.Settings.ViewerWindowHeight = _videoViewport.Height;
                LocalConfiguration.Settings.ViewerWindowWidth = _videoViewport.Width;
                LocalConfiguration.Settings.ViewerWindowState = _videoViewport.WindowState;

                // Save the settings for the next startup
                LocalConfiguration.Save();
            }
            // Close the viewport if this main window is closing.
            _videoViewport.ShutDownViewer();
            _previewViewport.ShutDownPreviewer();
        }

        private void WhenDoneOption_Checked(object sender, RoutedEventArgs e)
        {
            // Reflect the selected option in the playlist, if applicable.
            if (!_displayUpdating && LoadedPlayList != null && LoadedPlayList.CurrentTrack != null)
            {
                // Which option applies?
                if ((bool)NextTake1Option.IsChecked)
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.Take1Preview2;
                }
                else if ((bool)NextTake2Option.IsChecked)
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.Take2Preview1;
                }
                else if ((bool)TakeMP1Option.IsChecked)
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.TakeMP1Preview1;
                }
                else if ((bool)TakeMP2Option.IsChecked)
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.TakeMP2Preview1;
                }
                else if ((bool)NextClipOption.IsChecked)
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.RunNextClip;
                }
                else if ((bool)NextNoActionOption.IsChecked)
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.NoAction;
                }

                UpdatePreviewViewer();
            }
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            // Stop the video in the player...
            _videoViewport.StopVideoPlayback();

            // Reset the ATEM program feed to something reasonable...
            if ((bool)NextTake2Option.IsChecked)
            {
                // Take 2, Preview 1 on ATEM
                _atemSwitcher.Take2Preview1();
            }
            else 
            {
                // Take 1, Preview 2 on ATEM
                _atemSwitcher.Take1Preview2();
            }

            // Stop the video playback activities (without invoking the When Done actions)
            CurrentRemainingLabel.Content = "0:00";
            _heartbeat.Stop();
            _playbackStarted = false;

            CurrentRemainingLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);
            CurrentRemainingCaptionLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);

            UpdatePlaybackDisplay();

        }

        private void TabControl_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (e.Source == TabList && PlaylistTabItem.IsSelected)
            {
                // Make sure that the playlist is synced with the current playlist item...
                if (LoadedPlayList.IsNotEmpty)
                {
                    PlaylistItems.SelectedIndex = LoadedPlayList.CurrentTrack.Sequence - 1;
                }
            }
        }

        private void SpoolUp_Tick(object sender, EventArgs e)
        {
            if (DateTime.Compare(DateTime.Now, _TimeToTakeTheClip) >= 0)
            {
                // Now switch the video for the clip to the program source...
                _atemSwitcher.TakeClip();
                _spoolup.Stop();
            }
        }

        private void AutoStart_Tick(object sender, EventArgs e)
        {
            if (LoadedPlayList is not null
                            && LoadedPlayList.IsNotEmpty
                            && LoadedPlayList.CurrentTrack is not null)
            {
                if (LoadedPlayList.CurrentTrack.WhenCuedStartOnClock)
                {
                    // Where are we with respect to the deadline?
                    // If passed, make sure that we're not restarting just because we recycled on the playlist.
                    // If the current time is more than 10 seconds beyond the intended start time, assume
                    // that we don't really want to start (because we've been there and done that).
                    // NOTE: Take this measurement before resetting the timer (which needs to happen either way)
                    TimeSpan delta = _CuedAutoStartTime - DateTime.Now;

                    if (delta.TotalSeconds <= 0)
                    {
                        // If we're going to start then reset so as not to restart later.
                        HoldCountdown();
                        // Click the RUN button automatically...
                        RunButton_Click(sender, new RoutedEventArgs());
                    }
                    else
                    {
                        // Deadline still coming. Show the countdown.
                        SetAutoCountdownDisplay(true, (int)Math.Round(delta.TotalSeconds));
                    }
                }
            }
        }

        private void LoadedPlayList_CurrentItemChangedEvent(object sender, PlaylistCurrentItemChangedEventArgs e)
        {
            ApplyCueNextVideoSetting();

            StartCountdownIfAppropriate();
        }

        /// <summary>
        /// Check to see if the cued video has an automatic start countdown and kick it off if appropriate.
        /// </summary>
        private void StartCountdownIfAppropriate()
        {
            //Do the countdown if appropriate to the selected item.
            if (LoadedPlayList is not null && LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                if (LoadedPlayList.CurrentTrack.WhenCuedStartOnClock
                    && TimeOnly.TryParse(LoadedPlayList.CurrentTrack.CuedStartTime, out TimeOnly _startDownClockTime))
                {
                    _CuedAutoStartTime = DateTime.Today
                        .AddHours(_startDownClockTime.Hour)
                        .AddMinutes(_startDownClockTime.Minute)
                        .AddSeconds(_startDownClockTime.Second);

                    // Start counting down
                    _autostart.Start();
                    return;
                }
            }
            // If we get to this point we shouldn't be counting down.
            HoldCountdown();
        }

        /// <summary>
        /// Stop counting down to a given auto-start point
        /// </summary>
        private void HoldCountdown()
        {
            _CuedAutoStartTime = DateTime.MaxValue;
            if (_autostart is not null && _autostart.IsEnabled)
            {
                _autostart.Stop();
            }
            SetAutoCountdownDisplay(false, 0);
        }

        private void CueNextVideoCheckbox_Checked(object sender, RoutedEventArgs e)
        {
            //LocalConfiguration.Settings.CueNextVideo = true;
            ApplyCueNextVideoSetting();
        }

        private void CueNextVideoCheckbox_Unchecked(object sender, RoutedEventArgs e)
        {
            //LocalConfiguration.Settings.CueNextVideo = false;
            ApplyCueNextVideoSetting();
        }

        /// <summary>
        /// Show the cued video thumbnail if that's what the setting calls for and if there is one to show
        /// </summary>
        private void ApplyCueNextVideoSetting()
        {
            if (LocalConfiguration.Settings.CueNextVideo || (bool)CueNextVideoCheckbox.IsChecked)
            {
                _videoViewport.CueVideoFile(LoadedPlayList.CurrentTrack);
            }
            else
            {
                _videoViewport.CueVideoFile(null);
            }

            UpdatePreviewViewer();
        }

        private void RefreshThumbnailButton_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                double secondsSinceLastClick = DateTime.Now.Subtract(_LastManualSnapshotRefresh).TotalSeconds;
                int increment = 0;
                if (secondsSinceLastClick < 10.0)
                {
                    increment = 1;
                }
                LoadedPlayList.RefreshTrackPreview(increment);
                UpdatePreviewViewer();
                // Refresh the preview window if and as appropriate.
                if (LocalConfiguration.Settings.CueNextVideo || (bool)CueNextVideoCheckbox.IsChecked)
                {
                    // Cue the video.
                    _videoViewport.CueVideoFile(LoadedPlayList.CurrentTrack);
                }
                _LastManualSnapshotRefresh = DateTime.Now;
            }
        }

        private void UsePreviewWindow_Click(object sender, RoutedEventArgs e)
        {
            LocalConfiguration.Settings.UsePreviewWindow = (bool)UsePreviewWindow.IsChecked;
            UpdatePreviewViewer();
        }

        private void PreviewerShowStatus_Click(object sender, RoutedEventArgs e)
        {
            LocalConfiguration.Settings.PreviewShowStatus = (bool)PreviewerShowStatus.IsChecked;
            UpdatePreviewViewer();
        }

        private void PreviewerShowFile_Click(object sender, RoutedEventArgs e)
        {
            LocalConfiguration.Settings.PreviewShowFile = (bool)PreviewerShowFile.IsChecked;
            UpdatePreviewViewer();
        }

        private void PreviewerShowDetails_Click(object sender, RoutedEventArgs e)
        {
            LocalConfiguration.Settings.PreviewShowDetails = (bool)PreviewerShowDetails.IsChecked;
            UpdatePreviewViewer();
        }

        private void UpdatePreviewViewer()
        {
            // Is the viewer shown or "hidden" appropriately?  Change it if not.
            if (LocalConfiguration.Settings.UsePreviewWindow && _previewViewport.Mode == PreviewViewer.PreviewerMode.Hidden)
            {
                _previewViewport.Mode = PreviewViewer.PreviewerMode.Visible;
            }
            else if (!LocalConfiguration.Settings.UsePreviewWindow && _previewViewport.Mode == PreviewViewer.PreviewerMode.Visible)
            {
                _previewViewport.Mode = PreviewViewer.PreviewerMode.Hidden;
            }

            _previewViewport.RecheckOverlayVisibility();

            // What is the appropriate clip to preview?
            if ((bool)CueNextVideoCheckbox.IsChecked || _videoViewport.IsVideoPlaying)
            {
                // Show the subsequent track with the status "NEXT"
                if (LoadedPlayList.SubsequentTrack != null)
                {
                    // See if the track is already loaded...
                    if (!LoadedPlayList.SubsequentTrack.FullFilespec.Equals(_previewViewport.CurrentVideoFilespec))
                    {
                        // Load it...
                        _previewViewport.PreviewVideoFile(LoadedPlayList.SubsequentTrack);
                        _previewViewport.ClipStatus = PreviewViewer.VideoStatus.Next;
                        _previewViewport.PlaylistLength = LoadedPlayList.Tracks.Count;
                    }
                }
                else
                {
                    // Nothing to show.
                    if (_previewViewport.CurrentVideoFilespec.Length > 0)
                    {
                        _previewViewport.PreviewVideoFile(null);
                        _previewViewport.ClipStatus = PreviewViewer.VideoStatus.Unavailable;
                        _previewViewport.PlaylistLength = LoadedPlayList.Tracks.Count;
                    }
                }
            }
            else
            {
                // Show the current track with the status "CUED"
                if (LoadedPlayList.CurrentTrack != null)
                {
                    _previewViewport.ClipStatus = PreviewViewer.VideoStatus.Cued;
                    // Load it (or reload it) in case the When Done or playlist sequence has changed.
                    _previewViewport.PreviewVideoFile(LoadedPlayList.CurrentTrack);
                    _previewViewport.PlaylistLength = LoadedPlayList.Tracks.Count;
                }
                else
                {
                    // Nothing to show.
                    if (_previewViewport.CurrentVideoFilespec.Length > 0)
                    {
                        _previewViewport.PreviewVideoFile(null);
                        _previewViewport.ClipStatus = PreviewViewer.VideoStatus.Unavailable;
                        _previewViewport.PlaylistLength = LoadedPlayList.Tracks.Count;
                    }
                }
            }
        }

        private void RunActionRollClip_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                LoadedPlayList.CurrentTrack.OnRunRollClip = (bool)RunActionRollClip.IsChecked;
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void RunActionTakeClip_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                LoadedPlayList.CurrentTrack.OnRunTakeClip = (bool)RunActionTakeClip.IsChecked;
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void RunActionMacro_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                LoadedPlayList.CurrentTrack.OnRunExecuteMacro = (bool)RunActionMacro.IsChecked;
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void WhenDoneMacro_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                LoadedPlayList.CurrentTrack.WhenDoneExecuteMacro = (bool)WhenDoneMacro.IsChecked;
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void RunMacroName_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                if (RunMacroName.SelectedIndex > 0)
                {
                    LoadedPlayList.CurrentTrack.OnRunMacroName = RunMacroName.SelectedItem.ToString();
                }
                else
                {
                    LoadedPlayList.CurrentTrack.OnRunMacroName = string.Empty;
                }
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void WhenDoneMacroName_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                if (WhenDoneMacroName.SelectedIndex > 0)
                {
                    LoadedPlayList.CurrentTrack.WhenDoneMacroName = WhenDoneMacroName.SelectedItem.ToString();
                }
                else
                {
                    LoadedPlayList.CurrentTrack.WhenDoneMacroName = string.Empty;
                }
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void RunActionNormal_Checked(object sender, RoutedEventArgs e)
        {
            RunActionClick(PlaylistItem.RunAction.Normal);
        }

        private void RunActionCustom_Checked(object sender, RoutedEventArgs e)
        {
            RunActionClick(PlaylistItem.RunAction.Custom);
        }

        private void RunActionClick(PlaylistItem.RunAction selectedAction)
        {
            if (!_initializing)
            {
                if (LoadedPlayList.IsNotEmpty)
                {
                    LoadedPlayList.CurrentTrack.Run = selectedAction;
                    if (selectedAction == PlaylistItem.RunAction.Normal && (bool)RunActionMacro.IsChecked)
                    {
                        AutoStartCuedClip.IsChecked = false;
                        AutoStartTimeOfDay.IsEnabled = (bool)AutoStartCuedClip.IsChecked;
                        AutoStartTimeOfDay.IsReadOnly = (bool)!AutoStartCuedClip.IsChecked;
                        RunActionRollClip.IsChecked = true;
                        RunActionTakeClip.IsChecked = true;
                        RunActionMacro.IsChecked = false;
                    }
                    if (!_initializing)
                    {
                        PlaylistItems.Items.Refresh();
                    }
                }
                UpdatePlaybackDisplay();
            }
        }

        private void Grid_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
               e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
        }

        private void Grid_Drop(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                // Get the list of file(s) being dropped...
                string[] droppedFiles = (string[])e.Data.GetData(DataFormats.FileDrop);
                int count = 0;

                using (new WaitCursor())
                {
                    // Load each one...
                    foreach (var filespec in droppedFiles)
                    {
                        if (droppedFiles.Length == 1)
                        {
                            FileLoadingLabel.Content = "Loading file...";
                            FileLoadingLabel.Refresh();
                        }
                        else
                        {
                            count++;
                            FileLoadingLabel.Content = "Loading file " + count.ToString() + " of " + droppedFiles.Length.ToString() + "...";
                            FileLoadingLabel.Refresh();
                        }
                        LoadedPlayList.AppendTrack(filespec);
                    }
                }
                FileLoadingLabel.Content = string.Empty;

                // Show and then pick the last just-added track
                RefreshPlaylistDisplay();
                PlaylistItems.SelectedIndex = PlaylistItems.Items.Count - 1;
                UpdatePlaybackDisplay();
            }
        }

        private void HideScreenViewerWhileIdle_Checked(object sender, RoutedEventArgs e)
        {
            _videoViewport.HideWhenIdle = true;
        }

        private void HideScreenViewerWhileIdle_Unchecked(object sender, RoutedEventArgs e)
        {
            _videoViewport.HideWhenIdle = false;
        }

        private void AutoStartCuedClip_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty)
            {
                LoadedPlayList.CurrentTrack.WhenCuedStartOnClock = (bool)AutoStartCuedClip.IsChecked;
                AutoStartTimeOfDay.IsEnabled = LoadedPlayList.CurrentTrack.WhenCuedStartOnClock;
                AutoStartTimeOfDay.IsReadOnly = !AutoStartTimeOfDay.IsEnabled;
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void AutoStartTimeOfDay_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (LoadedPlayList is not null
                && LoadedPlayList.IsNotEmpty 
                && LoadedPlayList.CurrentTrack is not null)
            {
                if (LoadedPlayList.CurrentTrack.WhenCuedStartOnClock)
                {
                    if (TimeOnly.TryParse(AutoStartTimeOfDay.Text, out TimeOnly clockTime))
                    {
                        LoadedPlayList.CurrentTrack.CuedStartTime = clockTime.ToString(TwentyFourHourClockFormat);
                    }
                    else
                    {
                        // TODO: Modify this so that invalid auto start time input is flagged to the user
                        //       in addition to replacing bad input with a valid default time.
                        LoadedPlayList.CurrentTrack.CuedStartTime = new TimeOnly(0, 0).ToString(TwentyFourHourClockFormat);
                    }
                }
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
            // If the text is changed but not by direct user entry, see if it's time to start counting down.
            if (!AutoStartTimeOfDay.IsFocused)
            {
                StartCountdownIfAppropriate();
            }
        }

        private void AutoStartTimeOfDay_GotFocus(object sender, RoutedEventArgs e)
        {
            HoldCountdown();
        }

        private void AutoStartTimeOfDay_LostFocus(object sender, RoutedEventArgs e)
        {
            StartCountdownIfAppropriate();
        }

        /// <summary>
        /// Shows or hides CurrentRemainingLabel and CurrentRemainingCaptionLabel and formats them accordingly
        /// based on the countdown to the auto-start of the cued video.
        /// </summary>
        /// <param name="show">True when the countdown is to be shown, false to be hidden</param>
        /// <param name="secondsToGo">The number of seconds to go before auto-starting</param>
        private void SetAutoCountdownDisplay(bool show, int secondsToGo)
        {
            if (show)
            {
                GridCurrentRemaining.Visibility = System.Windows.Visibility.Visible; 
                CurrentRemainingLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);
                CurrentRemainingCaptionLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);
                BorderCurrentTimeRemaining.Background = AppResources.DefinedColour(AppResources.StaticResource.CountdownNormalBackgroundBrush);
                BorderCurrentTimeRemaining.BorderBrush = AppResources.DefinedColour(AppResources.StaticResource.CountdownNormalBackgroundBorderBrush);
                CurrentRemainingLabel.Content = TimeFromSeconds(secondsToGo);
                CurrentRemainingCaptionLabel.Content = "Until RUN";
            }
            else if(!_initializing)
            {
                GridCurrentRemaining.Visibility = System.Windows.Visibility.Hidden;
                CurrentRemainingLabel.Content = "0:00";
                CurrentRemainingCaptionLabel.Content = "Remaining";
            }
        }

        private void TestSlider_Loaded(object sender, RoutedEventArgs e)
        {
            Border border = FindVisualChildByName<Border>(this, "TrackBackground");
            if (border is not null)
            {
                border.Background = Brushes.Blue;
                border.BorderBrush = Brushes.Green;
            }
            TickBar bottomTicks = FindVisualChildByName<TickBar>(this, "BottomTick");
            if (bottomTicks is not null)
            {
                bottomTicks.Fill = Brushes.Red;
            }
            TickBar topTicks = FindVisualChildByName<TickBar>(this, "TopTick");
            if (topTicks is not null)
            {
                topTicks.Fill = Brushes.Purple;
            }
            Thumb sliderThumb = FindVisualChildByName<Thumb>(this, "Thumb");
            if (sliderThumb is not null)
            {
                sliderThumb.BorderBrush = Brushes.Yellow;
                sliderThumb.Background = Brushes.Goldenrod;
            }
            Ellipse elipse = FindVisualChildByName<Ellipse>(sliderThumb, "Ellipse");
            if (elipse is not null)
            {
                elipse.Stroke = Brushes.Purple;
            }
            ////if (sender is Slider)
            ////{
            ////    Slider ctl = (Slider)sender;
            ////    SolidColorBrush rsc = (SolidColorBrush)(ctl.TryFindResource("SliderThumbBackground"));
            ////    rsc = new SolidColorBrush(Color.FromRgb(255, 255, 30));
            ////}
        }

        private static T FindVisualChildByName<T>(DependencyObject parent, string name) where T : DependencyObject
        {
            if (parent is not null)
            {
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                {
                    var child = VisualTreeHelper.GetChild(parent, i);
                    string controlName = child.GetValue(Control.NameProperty) as string;
                    if (controlName == name)
                    {
                        return child as T;
                    }
                    else
                    {
                        T result = FindVisualChildByName<T>(child, name);
                        if (result != null)
                            return result;
                    }
                }
            }
            return null;
        }
    }
}
