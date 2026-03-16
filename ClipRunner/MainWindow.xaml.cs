using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Mooseware.ClipRunner.Configuration;
using Mooseware.ClipRunner.Controls;
using Mooseware.ClipRunner.Themes.Styles;
using Mooseware.ClipRunner.ViewModels;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {

        /// <summary>
        /// Host for listening to HTTP API calls (for example, from a Companion-powered Stream Deck)
        /// </summary>
        private readonly IHost _host;

        /// <summary>
        /// Application settings loaded from the appsettings.json file at application startup
        /// </summary>
        private readonly AppSettings _appSettings;

        /// <summary>
        /// The queue of messages being received via the HTTP API
        /// </summary>
        private readonly ConcurrentQueue<ApiMessage> _messageQueue;

        /// <summary>
        /// Information to be recorded in a temporary (shared) file that passes current state information back via the HTTP API
        /// </summary>
        private StatusApiViewModel _lastRecordedStatusApiViewModel = new();

        /// <summary>
        /// Timer for ticking through a loop to look for queued messages
        /// </summary>
        private readonly DispatcherTimer _apiHeartbeat;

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
        private Switcher? _atemSwitcher;

        /// <summary>
        /// A list of videos to be played
        /// </summary>
        public Playlist LoadedPlayList { get; private set; }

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

        /// <summary>
        /// The full path and filespec of the temporary file where the UI thread and the HTTP API thread exchange status information
        /// </summary>
        private string _statusApiDetailsFilespec = string.Empty;

        /// <summary>
        /// The Mutex name to use for the status file. DWR: this must also be set in HomeController.cs to an identical value!
        /// </summary>
        private const string _statusApiFilespecMutex = "ClipRunnerStatusFile";

        public MainWindow(ConcurrentQueue<ApiMessage> msgQueue, IOptions<Configuration.AppSettings> appSettings)
        {
            InitializeComponent();

            // Set the local reference to the (singleton) ConcurrentQueue for the UI thread.
            _messageQueue = msgQueue;

            // Get a DI reference to the appsettings.json configuration data
            _appSettings = appSettings.Value;

            // Set up the heartbeat time that watches for incoming HTTP requests
            _apiHeartbeat = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(100)
            };
            _apiHeartbeat.Tick += ApiHeartbeat_Tick;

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

            _spoolUpDelayInMilliseconds = (int)Math.Round(Config.User.SpoolupDelay * 1000,0);

            //Get the base URL for .UseUrls() from the App.config settings file
            string webApiRootUrl = _appSettings.WebApiUrlRoot;
            string webApiUrlPort = _appSettings.WebApiUrlPort;

            // Create the background Web API server running within this WPF app...
            var builder = Host.CreateDefaultBuilder()
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseStartup<Startup>();
                    webBuilder.UseUrls(webApiRootUrl + ":" + webApiUrlPort);
                });

            // Pass a reference to the ConcurrentQueue for the web server thread so that web APIs can add to the queue
            builder.ConfigureServices((hostContext, services) =>
            {
                services.AddSingleton<ConcurrentQueue<ApiMessage>>(_messageQueue);
            });
            _host = builder.Build();
            _host.Start();


            _videoViewport.Show();

            _previewViewport.WindowState = WindowState.Minimized;
            _previewViewport.Show();

            _initializing = false;
            FileLoadingLabel.Content = string.Empty;
            SetCmdStatus();
        }

        /////// <summary>
        /////// Load the settings from local storage or apply defaults, if necessary.
        /////// </summary>
        ////private void LoadSettings()
        ////{
        ////    ////bool dirty = false;

        ////    Config.User.Reload();

            ////LocalConfiguration.Load();
            ////// Set default values if they aren't covered in the local settings
            ////// (but only where this is appropriate)
            //////
            ////if (string.IsNullOrEmpty(Config.User.AtemIpAddress))
            ////{
            ////    Config.User.AtemIpAddress = Properties.Settings.Default.AtemIpAddress;
            ////    dirty = true;
            ////}
            ////if (string.IsNullOrEmpty(Config.User.Input1Name))
            ////{
            ////    Config.User.Input1Name = Properties.Settings.Default.Input1Name;
            ////    dirty = true;
            ////}
            ////if (string.IsNullOrEmpty(Config.User.Input2Name))
            ////{
            ////    Config.User.Input2Name = Properties.Settings.Default.Input2Name;
            ////    dirty = true;
            ////}
            ////if (string.IsNullOrEmpty(Config.User.InputMP1Name))
            ////{
            ////    Config.User.InputMP1Name = Properties.Settings.Default.InputMP1Name;
            ////    dirty = true;
            ////}
            ////if (string.IsNullOrEmpty(Config.User.InputMP2Name))
            ////{
            ////    Config.User.InputMP2Name = Properties.Settings.Default.InputMP2Name;
            ////    dirty = true;
            ////}
            ////if (string.IsNullOrEmpty(Config.User.InputClipName))
            ////{
            ////    Config.User.InputClipName = Properties.Settings.Default.InputClipName;
            ////    dirty = true;
            ////}
            ////if (Config.User.SpoolupDelay <= 0)
            ////{
            ////    Config.User.SpoolupDelay = Properties.Settings.Default.SpoolupDelay;
            ////    dirty = true;
            ////}
            ////_spoolUpDelayInMilliseconds = (int)(Config.User.SpoolupDelay * 1000);
            ////if (Config.User.CountdownWarning <= 0)
            ////{
            ////    Config.User.CountdownWarning = Properties.Settings.Default.CountdownWarning;
            ////    dirty = true;
            ////}
            ////if (Config.User.PreviewWindowHeight <= 0)
            ////{
            ////    Config.User.PreviewWindowHeight = _previewViewport.Height;
            ////    dirty = true;
            ////}
            ////if (Config.User.PreviewWindowWidth <= 0)
            ////{
            ////    Config.User.PreviewWindowWidth = _previewViewport.Width;
            ////    dirty = true;
            ////}
            ////if (Config.User.ViewerWindowHeight <= 0)
            ////{
            ////    Config.User.ViewerWindowHeight = _videoViewport.Height;
            ////    dirty = true;
            ////}
            ////if (Config.User.ViewerWindowWidth <= 0)
            ////{
            ////    Config.User.ViewerWindowWidth = _videoViewport.Width;
            ////    dirty = true;
            ////}

            ////if (dirty)
            ////{
            ////    LocalConfiguration.Save();
            ////}
        ////}

        /// <summary>
        /// Establish an API connection with the ATEM video switcher
        /// </summary>
        private void ConnectToAtem()
        {
            List<string> macros = [];

            // Apply ATEM settings and start the switcher connection.
            _atemSwitcher = new Switcher(
                Config.User.AtemIpAddress,
                Config.User.Input1Name,
                Config.User.Input2Name,
                Config.User.InputMP1Name,
                Config.User.InputMP2Name,
                Config.User.InputClipName);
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
            RunButtonWork();
        }

        /// <summary>
        /// Do the work that should happen when the run button is clicked 
        /// in the UI or when the equivalent HTTP API call is handled.
        /// </summary>
        private void RunButtonWork()
        {
            if (LoadedPlayList is not null && LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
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
                    _atemSwitcher?.RunMacro(LoadedPlayList.CurrentTrack.OnRunMacroName);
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
                Config.User.Reload();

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
            if (!_initializing && LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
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
            if (LoadedPlayList.CurrentTrack is not null 
                && LoadedPlayList.CurrentTrack.WhenDoneExecuteMacro)
            {
                _atemSwitcher?.RunMacro(LoadedPlayList.CurrentTrack.WhenDoneMacroName);
            }
            if ((bool)(NextNoActionOption.IsChecked ?? false))
            {
                // Take no further action
            }
            else
            {
                // Increment the current clip index or reset to the beginning if the last clip has been played.
                LoadedPlayList.NextTrack(true);

                if ((bool)(NextTake1Option.IsChecked ?? false))
                {
                    // Take 1, Preview 2 on ATEM
                    _atemSwitcher?.Take1Preview2();
                }
                else if ((bool)(NextTake2Option.IsChecked ?? false))
                {
                    // Take 2, Preview 1 on ATEM
                    _atemSwitcher?.Take2Preview1();
                }
                else if ((bool)(TakeMP1Option.IsChecked ?? false))
                {
                    // Take MP1, Preview 1 on ATEM
                    _atemSwitcher?.TakeMP1Preview1();
                }
                else if ((bool)(TakeMP2Option.IsChecked ?? false))
                {
                    // Take MP2, Preview 1 on ATEM
                    _atemSwitcher?.TakeMP2Preview1();
                }
                else if ((bool)(NextClipOption.IsChecked ?? false))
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
            Config.User.Reload();

            // Restore window positions and sizes if that is the current setting
            if (Config.User.RestoreWindowPositionAtStart)
            {
                this.Top = Config.User.MainWindowTop;
                this.Left = Config.User.MainWindowLeft;
                this.Height = Config.User.MainWindowHeight;
                // Main Window width is constrained so no need to meddle with this.

                // Adjust the size and location of the Viewer window
                if (Config.User.ViewerWindowState != WindowState.Minimized.ToString())
                {
                    if (Enum.TryParse(WindowState.GetType(), Config.User.ViewerWindowState, out object? windowState))
                    {
                        if (windowState is not null && windowState is WindowState state)
                        {
                            _videoViewport.WindowState = state;
                        }
                    }
                }
                else
                {
                    // If the viewer window was put away minimized (i.e. hide when idle) it should be restored to start
                    _videoViewport.WindowState = WindowState.Normal;
                }
                _videoViewport.Top = Config.User.ViewerWindowTop;
                _videoViewport.Left = Config.User.ViewerWindowLeft;
                _videoViewport.Width = Math.Max(Config.User.ViewerWindowWidth, 300);     // Impose a minimum
                _videoViewport.Height = Math.Max(Config.User.ViewerWindowHeight, 169);   // Roughly 16:9

                // Adjust the size and location of the PreviewViewer, if it's being used.
                if (Config.User.UsePreviewWindow)
                {
                    if (Enum.TryParse(WindowState.GetType(), Config.User.PreviewWindowState, out object? windowState))
                    {
                        if (windowState is not null && windowState is WindowState state)
                        {
                            _previewViewport.WindowState = state;
                        }
                    }
                    _previewViewport.Top = Config.User.PreviewWindowTop;
                    _previewViewport.Left = Config.User.PreviewWindowLeft;
                    _previewViewport.Height = Config.User.PreviewWindowHeight;
                    _previewViewport.Width = Config.User.PreviewWindowWidth;
                }
            }

            // Show the current application version number and copyright notice.
            string copyrightNotice = string.Empty;
            var attribs = Assembly.GetEntryAssembly()?.GetCustomAttributes(typeof(AssemblyCopyrightAttribute), false);
            if (attribs?.Length > 0)
            {
                copyrightNotice = ((AssemblyCopyrightAttribute)attribs[0]).Copyright;
            }
            AppVersionTextBlock.Text = "Version: "
                + Assembly.GetExecutingAssembly()?.GetName()?.Version?.ToString()
                + "  "
                + copyrightNotice;

            // Load the most recent playlist, if appropriate...
            if (Config.User.LoadMruPlaylistAtStart
                && Config.User.MruPlaylistFilespec != null
                && Config.User.MruPlaylistFilespec.Length > 0)
            {
                OpenPlaylistFromFile(Config.User.MruPlaylistFilespec);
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

            // Start looking for HTTP API messages...
            _apiHeartbeat.Start();

            // Clear out the design time content...
            FlashPlaybackMessage(string.Empty);
        }

        private void ShowOptions()
        {
            AtemIpAddressTextBox.Text = Config.User.AtemIpAddress;
            AtemInput1NameTextBox.Text = Config.User.Input1Name;
            AtemInput2NameTextBox.Text = Config.User.Input2Name;
            AtemInputMP1NameTextBox.Text = Config.User.InputMP1Name;
            AtemInputMP2NameTextBox.Text = Config.User.InputMP2Name;
            AtemInputClipNameTextBox.Text = Config.User.InputClipName;
            AtemSpoolupDelayTextBox.Text = ((double)Config.User.SpoolupDelay / 1000).ToString(_singleDecimalFormat);
            CountdownWarningTextBox.Text = Config.User.CountdownWarning.ToString();
            CueNextVideoCheckbox.IsChecked = Config.User.CueNextVideo;
            UsePreviewWindow.IsChecked = Config.User.UsePreviewWindow;
            PreviewerShowStatus.IsChecked = Config.User.PreviewShowStatus;
            PreviewerShowFile.IsChecked = Config.User.PreviewShowFile;
            PreviewerShowDetails.IsChecked = Config.User.PreviewShowDetails;
            AutoLoadLastPlaylistCheckbox.IsChecked = Config.User.LoadMruPlaylistAtStart;
            RestoreWindowPositionOnStartupCheckbox.IsChecked = Config.User.RestoreWindowPositionAtStart;
        }

        private void Heartbeat_Tick(object? sender, EventArgs e)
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

                if (secondsToGo > Config.User.CountdownWarning)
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
                    bool clearTheVideo = (LoadedPlayList.CurrentTrack is not null
                        && LoadedPlayList.CurrentTrack.WhenDone != PlaylistItem.WhenDoneAction.RunNextClip);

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

            if (AtemIpAddressTextBox.Text != Config.User.AtemIpAddress)
            {
                Config.User.AtemIpAddress = AtemIpAddressTextBox.Text;
                atemReconnectRequired = true;
            }
            if (AtemInput1NameTextBox.Text != Config.User.Input1Name)
            {
                Config.User.Input1Name = AtemInput1NameTextBox.Text;
                atemReconnectRequired = true;
            }
            if (AtemInput2NameTextBox.Text != Config.User.Input2Name)
            {
                Config.User.Input2Name = AtemInput2NameTextBox.Text;
                atemReconnectRequired = true;
            }
            if (AtemInputClipNameTextBox.Text != Config.User.InputClipName)
            {
                Config.User.InputClipName = AtemInputClipNameTextBox.Text;
                atemReconnectRequired = true;
            }
            if (AtemSpoolupDelayTextBox.Text != Config.User.SpoolupDelay.ToString(_singleDecimalFormat))
            {
                if (double.TryParse(AtemSpoolupDelayTextBox.Text, out double atemSpoolUpDelay))
                {
                    Config.User.SpoolupDelay = atemSpoolUpDelay;
                    _spoolUpDelayInMilliseconds = (int)Math.Round((atemSpoolUpDelay * 1000),0);
                }
                anySettingChanged = true;
            }

            if (CountdownWarningTextBox.Text != Config.User.CountdownWarning.ToString())
            {
                if (int.TryParse(CountdownWarningTextBox.Text, out int countdownWarning))
                {
                    Config.User.CountdownWarning = countdownWarning;
                }
                anySettingChanged = true;
            }

            if (CueNextVideoCheckbox.IsChecked != Config.User.CueNextVideo)
            {
                Config.User.CueNextVideo = (bool)(CueNextVideoCheckbox.IsChecked ?? false);
                anySettingChanged = true;
            }

            if (UsePreviewWindow.IsChecked != Config.User.UsePreviewWindow)
            {
                Config.User.UsePreviewWindow = (bool)(UsePreviewWindow.IsChecked ?? false);
                anySettingChanged = true;
            }

            if (PreviewerShowStatus.IsChecked != Config.User.PreviewShowStatus)
            {
                Config.User.PreviewShowStatus = (bool)(PreviewerShowStatus.IsChecked ?? false);
                anySettingChanged = true;
            }

            if (PreviewerShowFile.IsChecked != Config.User.PreviewShowFile)
            {
                Config.User.PreviewShowFile = (bool)(PreviewerShowFile.IsChecked ?? false);
                anySettingChanged = true;
            }

            if (PreviewerShowDetails.IsChecked != Config.User.PreviewShowDetails)
            {
                Config.User.PreviewShowDetails = (bool)(PreviewerShowDetails.IsChecked ?? false);
                anySettingChanged = true;
            }

            if (AutoLoadLastPlaylistCheckbox.IsChecked != Config.User.LoadMruPlaylistAtStart)
            {
                Config.User.LoadMruPlaylistAtStart = (bool)(AutoLoadLastPlaylistCheckbox.IsChecked ?? false);
                anySettingChanged = true;
            }

            if (RestoreWindowPositionOnStartupCheckbox.IsChecked != Config.User.RestoreWindowPositionAtStart)
            {
                Config.User.RestoreWindowPositionAtStart = (bool)(RestoreWindowPositionOnStartupCheckbox.IsChecked ?? false);
                anySettingChanged = true;
            }

            // TODO: FLESH OUT THE SAVING OF WINDOW POSITION CHANGES
            // THIS MIGHT NEED TO HAPPEN IN A SEPARATE SUB SINCE DON'T WANT TO FORCE SAVE OF OTHER SETTINGS

            if (anySettingChanged || atemReconnectRequired)
            {
                // Save settings changes...
                Config.User.Save();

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
            PlaylistPreviousWork();
        }

        /// <summary>
        /// Do the work required when the PlaylistPrevious button is pressed
        /// or the equivalent HTTP API call is received.
        /// </summary>
        private void PlaylistPreviousWork()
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
            PlaylistNextWork();
        }

        /// <summary>
        /// Do the work required when the PlaylistNext button is pressed or
        /// when the equivalent HTTP API command is received.
        /// </summary>
        private void PlaylistNextWork()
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
            bool? dialogSucceeded = dlg.ShowDialog();
            if (dialogSucceeded is not null && (bool)dialogSucceeded)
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
                Playlist? playlist = XmlFileHandler.ReadFromXmlFile<Playlist>(PlaylistFilespec);
                if (playlist is not null)
                {
                    LoadedPlayList = playlist;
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
                        Config.User.MruPlaylistFilespec = PlaylistFilespec;
                        Config.User.Save();
                    }
                    if (LoadedPlayList.IsNotEmpty)
                    {
                        LoadedPlayList.SetCurrentTrack(1);
                        PlaylistItems.SelectedIndex = 0;
                    }
                    SetMainWindowTitle();
                    RefreshPlaylistDisplay();
                }
            }
            else
            {
                if (Config.User.MruPlaylistFilespec.Length > 0)
                {
                    // Whatever it was, it's gone now...
                    Config.User.MruPlaylistFilespec = string.Empty;
                    Config.User.Save();
                }
            }
        }

        private void SetMainWindowTitle()
        {
            string title = "ClipRunner";
            if (LoadedPlayList is not null && LoadedPlayList.Name.Length > 0)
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
            Config.User.MruPlaylistFilespec = string.Empty;
            Config.User.Save();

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

            bool? result = dlg.ShowDialog();
            if (result is not null && (bool)result)
            {
                PlaylistFilespec = dlg.FileName;

                // Make a note of the new playlist filespec for the MRU setting...
                Config.User.MruPlaylistFilespec = PlaylistFilespec;
                Config.User.Save();
            }
            else
            {
                PlaylistFilespec = string.Empty;
            }
            return result ?? false;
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
            bool? dialogResult = dlg.ShowDialog();
            if (dialogResult is not null && (bool)dialogResult)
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
            PlaylistItemSequenceTextBox.Text = LoadedPlayList.CurrentTrack?.Sequence.ToString();

            RefreshPlaylistDisplay();
        }

        private void PlaylistSequenceLaterButton_Click(object sender, RoutedEventArgs e)
        {
            LoadedPlayList.MoveCurrentTrackDown();
            // Fix the sequence textbox...
            PlaylistItemSequenceTextBox.Text = LoadedPlayList.CurrentTrack?.Sequence.ToString();

            RefreshPlaylistDisplay();
        }

        private void ListView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            // Adjust the width of the file spec column to fit the available width.
            System.Windows.Controls.ListView lvw = (sender as System.Windows.Controls.ListView)!;
            System.Windows.Controls.GridView gvw = (lvw.View as System.Windows.Controls.GridView)!;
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
                    if (Config.User.CueNextVideo || (bool)(CueNextVideoCheckbox.IsChecked ?? false))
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
            if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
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
                        AutoStartTimeOfDay.IsEnabled = (bool)(AutoStartCuedClip.IsChecked ?? false);
                        AutoStartTimeOfDay.IsReadOnly = !(bool)(AutoStartCuedClip.IsChecked ?? false);
                    }
                    RunMacroName.IsEnabled = ((bool)RunActionMacro.IsEnabled && (bool)(RunActionMacro.IsChecked ?? false));
                    WhenDoneMacro.IsEnabled = true;
                    WhenDoneMacroName.IsEnabled = (bool)(WhenDoneMacro.IsChecked ?? false);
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

        private async void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            _heartbeat.Stop();
            _apiHeartbeat.Stop();

            // See https://stackoverflow.com/questions/67674514/hosting-an-asp-web-api-inside-a-wpf-app-wont-stop-gracefully
            // for why this particular sequence of events are required to allow the _host to be shut down gracefully when
            // the WPF application is shut down.
            e.Cancel = true;
            await _host.StopAsync();
            _host.Dispose();

            // Record window positions, if the settings indicate that this is the desired behaviour
            if (RestoreWindowPositionOnStartupCheckbox.IsChecked == true)
            {
                // Save this setting, which may or may not have been APPLY(ed) by the user
                Config.User.RestoreWindowPositionAtStart = true;
                // Save the main window location and size
                Config.User.MainWindowLeft = this.Left;
                Config.User.MainWindowTop = this.Top;
                Config.User.MainWindowHeight = this.Height;
                // Note: Main window width is constrained, so no need to track this.

                // Save the preview viewer window location and size, if it's being shown
                if (Config.User.UsePreviewWindow)
                {
                    Config.User.PreviewWindowLeft = _previewViewport.Left;
                    Config.User.PreviewWindowTop = _previewViewport.Top;
                    Config.User.PreviewWindowHeight = _previewViewport.Height;
                    Config.User.PreviewWindowWidth = _previewViewport.Width;
                    Config.User.PreviewWindowState = _previewViewport.WindowState.ToString();
                }

                // Save the clip viewer window location and size
                Config.User.ViewerWindowLeft = _videoViewport.Left;
                Config.User.ViewerWindowTop = _videoViewport.Top;
                Config.User.ViewerWindowHeight = _videoViewport.Height;
                Config.User.ViewerWindowWidth = _videoViewport.Width;
                Config.User.ViewerWindowState = _videoViewport.WindowState.ToString();

                // Save the settings for the next startup
                Config.User.Save();
            }
            // Close the viewport if this main window is closing.
            _videoViewport.ShutDownViewer();
            _previewViewport.ShutDownPreviewer();

            try
            {
                this.Closing -= Window_Closing;
                Close();
            }
            catch (Exception)
            {   // Sometimes timing gets out of whack.
                Thread.Sleep(200);
            }

        }

        private void WhenDoneOption_Checked(object sender, RoutedEventArgs e)
        {
            // Reflect the selected option in the playlist, if applicable.
            if (!_displayUpdating && LoadedPlayList != null && LoadedPlayList.CurrentTrack != null)
            {
                // Which option applies?
                if ((bool)(NextTake1Option.IsChecked ?? false))
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.Take1Preview2;
                }
                else if ((bool)(NextTake2Option.IsChecked ?? false))
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.Take2Preview1;
                }
                else if ((bool)(TakeMP1Option.IsChecked ?? false))
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.TakeMP1Preview1;
                }
                else if ((bool)(TakeMP2Option.IsChecked ?? false))
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.TakeMP2Preview1;
                }
                else if ((bool)(NextClipOption.IsChecked ?? false))
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.RunNextClip;
                }
                else if ((bool)(NextNoActionOption.IsChecked ?? false))
                {
                    LoadedPlayList.CurrentTrack.WhenDone = PlaylistItem.WhenDoneAction.NoAction;
                }

                UpdatePreviewViewer();
            }
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            StopButtonWork();
        }

        /// <summary>
        /// Do the work that needs to happen when the Stop button is clicked
        /// or the equivalent command is received via the HTTP API.
        /// </summary>
        private void StopButtonWork()
        {
            // Stop the video in the player...
            _videoViewport.StopVideoPlayback();

            // Reset the ATEM program feed to something reasonable...
            if ((bool)(NextTake2Option.IsChecked ?? false))
            {
                // Take 2, Preview 1 on ATEM
                _atemSwitcher?.Take2Preview1();
            }
            else
            {
                // Take 1, Preview 2 on ATEM
                _atemSwitcher?.Take1Preview2();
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
                if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
                {
                    PlaylistItems.SelectedIndex = LoadedPlayList.CurrentTrack.Sequence - 1;
                }
                else
                {
                    PlaylistItems.SelectedIndex = -1;
                }
            }
        }

        private void SpoolUp_Tick(object? sender, EventArgs e)
        {
            if (DateTime.Compare(DateTime.Now, _TimeToTakeTheClip) >= 0)
            {
                // Now switch the video for the clip to the program source...
                _atemSwitcher?.TakeClip();
                _spoolup.Stop();
            }
        }

        private void AutoStart_Tick(object? sender, EventArgs e)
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

                    if (delta.TotalSeconds <= 0 && sender is not null)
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

        private void LoadedPlayList_CurrentItemChangedEvent(object? sender, PlaylistCurrentItemChangedEventArgs e)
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
            //Config.User.CueNextVideo = true;
            ApplyCueNextVideoSetting();
        }

        private void CueNextVideoCheckbox_Unchecked(object sender, RoutedEventArgs e)
        {
            //Config.User.CueNextVideo = false;
            ApplyCueNextVideoSetting();
        }

        /// <summary>
        /// Show the cued video thumbnail if that's what the setting calls for and if there is one to show
        /// </summary>
        private void ApplyCueNextVideoSetting()
        {
            if (Config.User.CueNextVideo || (bool)(CueNextVideoCheckbox.IsChecked ?? false))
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
                if (Config.User.CueNextVideo || (bool)(CueNextVideoCheckbox.IsChecked ?? false))
                {
                    // Cue the video.
                    _videoViewport.CueVideoFile(LoadedPlayList.CurrentTrack);
                }
                _LastManualSnapshotRefresh = DateTime.Now;
            }
        }

        private void UsePreviewWindow_Click(object sender, RoutedEventArgs e)
        {
            Config.User.UsePreviewWindow = (bool)(UsePreviewWindow.IsChecked ?? false);
            UpdatePreviewViewer();
        }

        private void PreviewerShowStatus_Click(object sender, RoutedEventArgs e)
        {
            Config.User.PreviewShowStatus = (bool)(PreviewerShowStatus.IsChecked ?? false);
            UpdatePreviewViewer();
        }

        private void PreviewerShowFile_Click(object sender, RoutedEventArgs e)
        {
            Config.User.PreviewShowFile = (bool)(PreviewerShowFile.IsChecked ?? false);
            UpdatePreviewViewer();
        }

        private void PreviewerShowDetails_Click(object sender, RoutedEventArgs e)
        {
            Config.User.PreviewShowDetails = (bool)(PreviewerShowDetails.IsChecked ?? false);
            UpdatePreviewViewer();
        }

        private void UpdatePreviewViewer()
        {
            // Is the viewer shown or "hidden" appropriately?  Change it if not.
            if (Config.User.UsePreviewWindow && _previewViewport.Mode == PreviewViewer.PreviewerMode.Hidden)
            {
                _previewViewport.Mode = PreviewViewer.PreviewerMode.Visible;
            }
            else if (!Config.User.UsePreviewWindow && _previewViewport.Mode == PreviewViewer.PreviewerMode.Visible)
            {
                _previewViewport.Mode = PreviewViewer.PreviewerMode.Hidden;
            }

            _previewViewport.RecheckOverlayVisibility();

            // What is the appropriate clip to preview?
            if ((bool)(CueNextVideoCheckbox.IsChecked ?? false) || _videoViewport.IsVideoPlaying)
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
            if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                LoadedPlayList.CurrentTrack.OnRunRollClip = (bool)(RunActionRollClip.IsChecked ?? false);
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void RunActionTakeClip_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                LoadedPlayList.CurrentTrack.OnRunTakeClip = (bool)(RunActionTakeClip.IsChecked ?? false);
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void RunActionMacro_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                LoadedPlayList.CurrentTrack.OnRunExecuteMacro = (bool)(RunActionMacro.IsChecked ?? false);
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void WhenDoneMacro_Click(object sender, RoutedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                LoadedPlayList.CurrentTrack.WhenDoneExecuteMacro = (bool)(WhenDoneMacro.IsChecked ?? false);
                if (!_initializing)
                {
                    PlaylistItems.Items.Refresh();
                }
            }
            UpdatePlaybackDisplay();
        }

        private void RunMacroName_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                if (RunMacroName.SelectedIndex > 0 && RunMacroName.SelectedItem is not null)
                {
                    LoadedPlayList.CurrentTrack.OnRunMacroName
                        = (RunMacroName.SelectedItem.ToString()) ?? string.Empty;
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
            if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                if (WhenDoneMacroName.SelectedIndex > 0 && WhenDoneMacroName.SelectedItem is not null)
                {
                    LoadedPlayList.CurrentTrack.WhenDoneMacroName
                        = (WhenDoneMacroName.SelectedItem.ToString()) ?? string.Empty;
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
                if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
                {
                    LoadedPlayList.CurrentTrack.Run = selectedAction;
                    if (selectedAction == PlaylistItem.RunAction.Normal && (bool)(RunActionMacro.IsChecked ?? false))
                    {
                        AutoStartCuedClip.IsChecked = false;
                        AutoStartTimeOfDay.IsEnabled = (bool)(AutoStartCuedClip.IsChecked ?? false);
                        AutoStartTimeOfDay.IsReadOnly = (bool)!(AutoStartCuedClip.IsChecked ?? false);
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
            if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                LoadedPlayList.CurrentTrack.WhenCuedStartOnClock = (bool)(AutoStartCuedClip.IsChecked ?? false);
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
            else if (!_initializing)
            {
                GridCurrentRemaining.Visibility = System.Windows.Visibility.Hidden;
                CurrentRemainingLabel.Content = "0:00";
                CurrentRemainingCaptionLabel.Content = "Remaining";
            }
        }

        private static T? FindVisualChildByName<T>(DependencyObject parent, string name) where T : DependencyObject
        {
            if (parent is not null)
            {
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                {
                    var child = VisualTreeHelper.GetChild(parent, i);
                    string? controlName = child.GetValue(Control.NameProperty) as string;
                    if (controlName == name && child is not null)
                    {
                        return child as T;
                    }
                    else
                    {
                        T? result = FindVisualChildByName<T>(child!, name);
                        if (result is not null)
                            return result;
                    }
                }
            }
            return null;
        }

        private void ApiHeartbeat_Tick(object? sender, EventArgs e)
        {
            // Check the current status (to be reported via the HTTP API) and update it if necessary.
            StatusApiViewModel currentStatus = new();

            if (!_initializing && LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                if (_videoViewport.IsVideoPlaying)
                {
                    currentStatus.Transport = "PLAYING";
                }
                else 
                {
                    currentStatus.Transport = "CUED";
                }
            }
            currentStatus.CanNext = PlayListNext.IsEnabled;
            currentStatus.CanPrevious = PlayListPrevious.IsEnabled;
            currentStatus.CanPlay = RunButton.IsEnabled;
            currentStatus.CanStop = StopButton.IsEnabled;
            currentStatus.IsAutoHiding = HideScreenViewerWhileIdle.IsChecked == true;
            if (NextTake1Option.IsChecked ?? false)
            {
                currentStatus.WhenDone = ApiMessage.WhenDoneTake1Pvw2;
            }
            else if (NextTake2Option.IsChecked ?? false)
            {
                currentStatus.WhenDone = ApiMessage.WhenDoneTake2Pvw1;
            }
            else if (TakeMP1Option.IsChecked ?? false)
            {
                currentStatus.WhenDone = ApiMessage.WhenDoneTakeMp1Pvw1;
            }
            else if (TakeMP2Option.IsChecked ?? false)
            {
                currentStatus.WhenDone = ApiMessage.WhenDoneTakeMp2Pvw1;
            }
            else if (NextClipOption.IsChecked ?? false)
            {
                currentStatus.WhenDone = ApiMessage.WhenDoneRunNext;
            }
            else if (NextNoActionOption.IsChecked ?? false)
            {
                currentStatus.WhenDone = ApiMessage.WhenDoneNoAction;
            }
            if (LoadedPlayList.IsNotEmpty && LoadedPlayList.CurrentTrack is not null)
            {
                currentStatus.Playlist = LoadedPlayList.CurrentTrack.Sequence.ToString()
                    + " of " + LoadedPlayList.Tracks.Count.ToString();
                TimeSpan duration = TimeSpan.FromSeconds(LoadedPlayList.CurrentTrack.LengthInSeconds);
                currentStatus.ClipHours = duration.Hours;
                currentStatus.ClipMinutes = duration.Minutes;
                currentStatus.ClipSeconds = duration.Seconds;
            }

            // Is the current status different in any way from the previously recorded status?
            if (currentStatus.Transport != _lastRecordedStatusApiViewModel.Transport
                || currentStatus.CanNext != _lastRecordedStatusApiViewModel.CanNext
                || currentStatus.CanPrevious != _lastRecordedStatusApiViewModel.CanPrevious
                || currentStatus.CanPlay != _lastRecordedStatusApiViewModel.CanPlay
                || currentStatus.CanStop != _lastRecordedStatusApiViewModel.CanStop
                || currentStatus.Playlist != _lastRecordedStatusApiViewModel.Playlist
                || currentStatus.WhenDone != _lastRecordedStatusApiViewModel.WhenDone
                || currentStatus.IsAutoHiding != _lastRecordedStatusApiViewModel.IsAutoHiding
                || currentStatus.ClipHours != _lastRecordedStatusApiViewModel.ClipHours
                || currentStatus.ClipMinutes != _lastRecordedStatusApiViewModel.ClipMinutes
                || currentStatus.ClipSeconds != _lastRecordedStatusApiViewModel.ClipSeconds)
            {
                // Record the current status to be used by the API for Status calls
                WriteStatusApiDetailsFile(currentStatus);
                _lastRecordedStatusApiViewModel = currentStatus;
            }

            // Look for API messages arrived since the last cycle...
            while (!_messageQueue.IsEmpty)
            {
                if (_messageQueue.TryDequeue(out ApiMessage? queueItem))
                {
                    if (queueItem is not null)
                    {
                        HandleApiCommand(queueItem);
                    }
                }
            }
        }

        /// <summary>
        /// Writes status information into a temporary file to be shared from the UI thread with the HTTP API background timer thread
        /// </summary>
        /// <param name="statusApiViewModel">An object containing the pertinent status data points</param>
        internal void WriteStatusApiDetailsFile(StatusApiViewModel statusApiViewModel)
        {
            // Make sure we have the file defined
            if (String.IsNullOrEmpty(_statusApiDetailsFilespec))
            {
                // Set the API details transfer file name DWR: this must be the same as in HomeController.cs
                _statusApiDetailsFilespec = Path.GetTempPath() + "ClipRunnerStatusAPI.json";
            }
            using var mutex = new Mutex(false, _statusApiFilespecMutex);
            var hasHandle = false;
            try
            {
                hasHandle = mutex.WaitOne(Timeout.Infinite, false);
                string content = JsonSerializer.Serialize(statusApiViewModel);
                File.WriteAllText(_statusApiDetailsFilespec, content);
            }
            catch (Exception)
            {
                throw;
            }
            finally
            {
                if (hasHandle)
                {
                    mutex.ReleaseMutex();
                }
            }
        }

        /// <summary>
        /// Process the commands received through the REST API 
        /// </summary>
        /// <param name="message">The API message details which specify what command to execute</param>
        private void HandleApiCommand(ApiMessage message)
        {
            string? flashMessage = null;

            // Make a message to flash to the UI so the operator knows that things are happening in the background
            flashMessage = message.Verb.ToString() + ": (" + message.Parameters + ")";

            // Do the actions requested by the API...
            switch (message.Verb)
            {
                case ApiMessageVerb.None:
                    break;
                case ApiMessageVerb.Transport:
                    switch (message.Parameters)
                    {
                        case ApiMessage.TransportPlay:
                            flashMessage = "Play current clip";
                            if (LoadedPlayList.CurrentTrack is not null
                                && RunButton.IsEnabled)
                            {
                                RunButtonWork();
                            }
                            else
                            {
                                flashMessage += " (unavailable)";
                            }
                            break;
                        case ApiMessage.TransportStop:
                            flashMessage = "Stop playback";
                            if (LoadedPlayList.CurrentTrack is not null
                                && StopButton.IsEnabled)
                            {
                                StopButtonWork();
                            }
                            else
                            {
                                flashMessage = " (unavailable)";
                            }
                            break;
                        default:
                            break;
                    }
                    break;
                case ApiMessageVerb.Playlist:
                    switch (message.Parameters)
                    {
                        case ApiMessage.PlaylistPrevious:
                            flashMessage = "Move to previous clip";
                            if (PlayListPrevious.IsEnabled)
                            {
                                PlaylistPreviousWork();
                            }
                            else
                            {
                                flashMessage += " (unable)";
                            }
                            break;
                        case ApiMessage.PlaylistNext:
                            flashMessage = "Move to next clip";
                            if (PlayListNext.IsEnabled)
                            {
                                PlaylistNextWork();
                            }
                            else
                            {
                                flashMessage += " (unable)";
                            }
                            break;
                        case ApiMessage.PlaylistFirst:
                            flashMessage = "Move to start of playlist";
                            if (FromTheTopButton.IsEnabled)
                            {
                                if (LoadedPlayList.IsNotEmpty)
                                {
                                    LoadedPlayList.SetCurrentTrack(1);
                                    UpdatePlaybackDisplay();
                                }
                            }
                            else
                            {
                                flashMessage += " (unable)";
                            }
                            break;
                        default:
                            break;
                    }
                    break;
                case ApiMessageVerb.WhenDone:
                    flashMessage = "When done: ";
                    switch (message.Parameters)
                    {
                        case ApiMessage.WhenDoneTake1Pvw2:
                            flashMessage += "Take 1 / Preview 2";
                            NextTake1Option.IsChecked = true;
                            break;
                        case ApiMessage.WhenDoneTake2Pvw1:
                            flashMessage += "Take 2 / Preview 1";
                            NextTake2Option.IsChecked = true;
                            break;
                        case ApiMessage.WhenDoneTakeMp1Pvw1:
                            flashMessage += "Take MP1 / Preview 1";
                            TakeMP1Option.IsChecked = true;
                            break;
                        case ApiMessage.WhenDoneTakeMp2Pvw1:
                            flashMessage += "Take MP2 / Preview 1";
                            TakeMP2Option.IsChecked = true;
                            break;
                        case ApiMessage.WhenDoneRunNext:
                            flashMessage += "Run Next Clip";
                            NextClipOption.IsChecked = true;
                            break;
                        case ApiMessage.WhenDoneNoAction:
                            flashMessage += "No Action";
                            NextNoActionOption.IsChecked = true;
                            break;
                        default:
                            flashMessage += "[Unknown Action]";
                            break;
                    }
                    break;
                case ApiMessageVerb.Viewer:
                    switch (message.Parameters)
                    {
                        case ApiMessage.ViewerHideIdle:
                            flashMessage = "Hide Viewer When Idle";
                            HideScreenViewerWhileIdle.IsChecked = true;
                            break;
                        case ApiMessage.ViewerShowIdle:
                            flashMessage = "Show Viewer When Idle";
                            HideScreenViewerWhileIdle.IsChecked = false;
                            break;
                        default:
                            break;
                    }
                    break;
                default:
                    break;
            }

            if (!string.IsNullOrEmpty(flashMessage))
            {
                FlashPlaybackMessage(flashMessage);
            }
        }

        /// <summary>
        /// Temporarily displays a message on the UI before fading it out.
        /// Used to indicate when a background action (like an API command) takes place
        /// </summary>
        /// <param name="message">The message to be shown</param>
        private void FlashPlaybackMessage(string message)
        {
            LowerRightCornerStatusMessages.Text = message;

            // Animate the PlaybackTabStatusMessages TextBlock opacity
            SineEase easing = new()
            {
                EasingMode = EasingMode.EaseOut
            };
            // NOTE: Want to go from 1.0 to 0.0 but start at 4.0 so the first 3/4 isn't effectively animating (yet)
            DoubleAnimation fadeOutAnimation = new(4.0, 0.0, TimeSpan.FromMilliseconds(2000))
            {
                EasingFunction = easing
            };

            LowerRightCornerStatusMessages.BeginAnimation(UIElement.OpacityProperty, fadeOutAnimation, HandoffBehavior.SnapshotAndReplace);
        }

    }
}

