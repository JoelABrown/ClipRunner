using Mooseware.ClipRunner.AtemApi;
using Mooseware.ClipRunner.Controls;
using Mooseware.ClipRunner.Properties;
using Mooseware.ClipRunner.Themes.Styles;
using Mooseware.ClipRunner.VlcApi;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _heartbeat;
        private const string _singleDecimalFormat = "0.#";

        private Switcher _atemSwitcher;
        private VlcPlayer _vlcPlayer;

        private int currentClipIndex = 0;
        private DateTime expectedTrackCompletion = DateTime.MinValue;
        private int spoolUpDelayInMilliseconds;

        public MainWindow()
        {
            InitializeComponent();

            _heartbeat = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(200)
            };
            _heartbeat.Tick += Heartbeat_Tick;

        }

        /// <summary>
        /// Load the settings from local storage or apply defaults, if necessary.
        /// </summary>
        private void LoadSettings()
        {
            bool dirty = false;

            LocalConfiguration.Load();
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.VlcBaseUri))
            {
                LocalConfiguration.Settings.VlcBaseUri = Properties.Settings.Default.VlcBaseUri;
                dirty = true;
            }
            if (string.IsNullOrEmpty(LocalConfiguration.Settings.VlcApiCreds))
            {
                LocalConfiguration.Settings.VlcApiCreds = Properties.Settings.Default.VlcApiCreds;
                dirty = true;
            }
            if (LocalConfiguration.Settings.VlcCountdownDelay <= 0)
            {
                LocalConfiguration.Settings.VlcCountdownDelay = Properties.Settings.Default.VlcCountdownDelay;
                dirty = true;
            }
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
            spoolUpDelayInMilliseconds = (int)(LocalConfiguration.Settings.SpoolupDelay * 1000);
            if (LocalConfiguration.Settings.CountdownWarning <= 0)
            {
                LocalConfiguration.Settings.CountdownWarning = Properties.Settings.Default.CountdownWarning;
                dirty = true;
            }
            // NOTE: LocalConfiguration.Settings.CueNextVideo will default to false if it's missing, which is OK.
            if (dirty)
            {
                LocalConfiguration.Save();
            }
        }

        private void ConnectToAtem()
        {
            // Apply ATEM settings and start the switcher connection.
            _atemSwitcher = new Switcher(
                LocalConfiguration.Settings.AtemIpAddress,
                LocalConfiguration.Settings.Input1Name,
                LocalConfiguration.Settings.Input2Name,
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
                if (_atemSwitcher.InputClipReady)
                {
                    InputClipStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Green;
                }
                else
                {
                    InputClipStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                }
            }
            else
            {
                AtemApiStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                Input1StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                Input2StatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                InputClipStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
            }
            SetPlaybackReadinessLedColour();
        }

        private async Task ConnectToVlc()
        {
            Uri baseVlcUri = new Uri(LocalConfiguration.Settings.VlcBaseUri);
            _vlcPlayer = new VlcPlayer(baseVlcUri, LocalConfiguration.Settings.VlcApiCreds);

            // Test the VLC Player to see where we're at...
            // Check the status of VLC player and handle error if not ready/connected.
            var vlcStatus = await _vlcPlayer.TestConnection();
            switch (vlcStatus)
            {
                case VlcPlayer.ConnectionStatus.NotTested:
                    VlcPlayerStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                    break;
                case VlcPlayer.ConnectionStatus.Passed:
                    VlcPlayerStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Green;
                    break;
                case VlcPlayer.ConnectionStatus.Failed:
                    VlcPlayerStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                    ////// This should happen automatically, but it might lag while waiting for a timeout, 
                    ////// so just force the value now to avoid potential confusion...
                    ////PlayListStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                    break;
                default:
                    break;
            }
            SetPlaybackReadinessLedColour();
        }

        private async void RunStopButton_Click(object sender, RoutedEventArgs e)
        {
            // Figure out where we are with the player...
            await _vlcPlayer.CheckPlayHeadStatus();

            if (_vlcPlayer.LatestPlayHeadStatus.StatusCode == PlayHeadStatus.Status.Playing)
            {
                // Stop playing the current clip...
                await _vlcPlayer.StopPlayback();

                // Stop the timer, if it hasn't stopped already...
                if (_heartbeat.IsEnabled)
                {
                    _heartbeat.Stop();
                }

                // Keep trying until the playback actually stops...
                while (_vlcPlayer.LatestPlayHeadStatus.StatusCode == PlayHeadStatus.Status.Playing)
                {
                    await _vlcPlayer.CheckPlayHeadStatus();
                    Thread.Sleep(100);
                }

                await RunEndOfClipAction();

            }
            else
            {
                // Start playing the next clip...
                Track trackToRun = _vlcPlayer.GetTrackBySequence(currentClipIndex);

                // Start the clip playback...
                await _vlcPlayer.PlayTrack(trackToRun.ID);

                // Get the playing information
                await _vlcPlayer.CheckPlayHeadStatus();

                // Figure out when this track is likely to be done...
                // Note: Allowing an extra second or so for VLC to catch up based on the API call...
                expectedTrackCompletion = DateTime.Now.AddSeconds((double)_vlcPlayer.LatestPlayHeadStatus.Remaining 
                    + LocalConfiguration.Settings.VlcCountdownDelay);
                
                // Start a countdown timer so we know progress and can guess the end time.
                _heartbeat.Start();

                // Apply a lag time for the video switch based on app settings.
                System.Threading.Thread.Sleep(spoolUpDelayInMilliseconds);

                // Now switch the video for the clip to the program source...
                _atemSwitcher.TakeClip();
            }
            // Update the display...
            UpdatePlaybackDisplay();
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            if (VlcPlayerStatusLed.SelectedColour == LightEmittingDiode.ColourOptions.Red)
            {
                // The VLC API wasn't connected last time it was checked. Try to reconnect...
                await ConnectToVlc();
            }
            await RefreshPlaylist();
        }

        private async Task RefreshPlaylist()
        { 
            try
            {
                // Load the playlist from VLC...
                await _vlcPlayer.ReadPlaylist();

                // Check what VLC is doing right now...
                await _vlcPlayer.CheckPlayHeadStatus();

                // Figure out what is the "current" clip based on the status of the play head...
                switch (_vlcPlayer.LatestPlayHeadStatus.StatusCode)
                {
                    case PlayHeadStatus.Status.Paused:
                        currentClipIndex = _vlcPlayer.TrackSequenceById(_vlcPlayer.LatestPlayHeadStatus.CurrentPlaylistID);
                        break;
                    case PlayHeadStatus.Status.Playing:
                        currentClipIndex = _vlcPlayer.TrackSequenceById(_vlcPlayer.LatestPlayHeadStatus.CurrentPlaylistID);
                        break;
                    case PlayHeadStatus.Status.Stopped:
                        currentClipIndex = 0;       // If we have no clip, use the first one.
                        break;
                    default:
                        break;
                }

                UpdatePlaybackDisplay();

                SetPlaybackReadinessLedColour();

                if (_vlcPlayer.LatestPlayHeadStatus.StatusCode != PlayHeadStatus.Status.Playing)
                {
                    await CueUpNextClip();
                }
            }
            catch (Exception ex)
            {
                VlcPlayerStatusLed.SelectedColour = LightEmittingDiode.ColourOptions.Red;
                // Swallow the error;
                System.Diagnostics.Debug.WriteLine(ex.ToString());
            }
        }

        private async void FromTheTopButton_Click(object sender, RoutedEventArgs e)
        {
            if (_vlcPlayer.Playlist.Count > 0)
            {
                currentClipIndex = 0;
                await CueUpNextClip();
                UpdatePlaybackDisplay();
            }
        }

        private void UpdatePlaybackDisplay()
        {
            if (_vlcPlayer != null && _vlcPlayer.Playlist.Count > 0)
            {
                // Get the current track based on it's ordinal index...
                var thisTrack = _vlcPlayer.GetTrackBySequence(currentClipIndex);

                CurrentContentFilespecLabel.Text = thisTrack.Name;
                CurrentContentDurationLabel.Content = "Duration: " + TimeFromSeconds(thisTrack.Duration)
                    + " [" + (currentClipIndex + 1).ToString() + " of " + _vlcPlayer.Playlist.Count.ToString() + "]";
                CurrentRemainingLabel.Content = TimeFromSeconds(_vlcPlayer.LatestPlayHeadStatus.Remaining);

                RunStopButton.IsEnabled = true;
                if (_vlcPlayer.LatestPlayHeadStatus.StatusCode == PlayHeadStatus.Status.Playing)
                {
                    GridCurrentRemaining.Visibility = System.Windows.Visibility.Visible;
                    CurrentContentStatusLabel.Content = "Playing:";
                    CurrentContentStatusLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.PlayingMainBrush);
                    RunStopButton.Content = "STOP";
                    RunStopButton.Foreground = AppResources.DefinedColour(AppResources.StaticResource.PlayingContrastBrush);
                    RunStopButton.Background = AppResources.DefinedColour(AppResources.StaticResource.PlayingMainBrush);
                    BorderCurrentClip.Background = AppResources.DefinedColour(AppResources.StaticResource.PlayingBackgroundBrush);
                    BorderCurrentClip.BorderBrush = AppResources.DefinedColour(AppResources.StaticResource.PlayingBackgroundBorderBrush);
                }
                else
                {
                    GridCurrentRemaining.Visibility = System.Windows.Visibility.Hidden;
                    CurrentContentStatusLabel.Content = "Cued:";
                    CurrentContentStatusLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.CuedMainBrush);
                    RunStopButton.Content = "RUN";
                    RunStopButton.Foreground = AppResources.DefinedColour(AppResources.StaticResource.CuedContrastBrush);
                    RunStopButton.Background = AppResources.DefinedColour(AppResources.StaticResource.CuedMainBrush);
                    BorderCurrentClip.Background = AppResources.DefinedColour(AppResources.StaticResource.CuedBackgroundBrush);
                    BorderCurrentClip.BorderBrush = AppResources.DefinedColour(AppResources.StaticResource.CuedBackgroundBorderBrush);
                    BorderCurrentTimeRemaining.Background = AppResources.DefinedColour(AppResources.StaticResource.CountdownNormalBackgroundBrush);
                    BorderCurrentTimeRemaining.BorderBrush = AppResources.DefinedColour(AppResources.StaticResource.CountdownNormalBackgroundBorderBrush);
                }

                if (currentClipIndex < _vlcPlayer.Playlist.Count - 1)
                {
                    var nextTrack = _vlcPlayer.GetTrackBySequence(currentClipIndex + 1);
                    NextContentFilespecLabel.Text = nextTrack.Name;
                    NextContentDurationLabel.Content = "Duration: " + TimeFromSeconds(nextTrack.Duration)
                    + " [" + (currentClipIndex + 2).ToString() + " of " + _vlcPlayer.Playlist.Count.ToString() + "]";
                }
                else
                {
                    NextContentFilespecLabel.Text = "(End of Playlist)";
                    NextContentDurationLabel.Content = "Sit back and relax!";
                }
            }
            else
            {
                // Handle the UI for the edge case of zero clips in the playlist.
                CurrentContentStatusLabel.Content = "NOTE:";
                CurrentContentFilespecLabel.Text = "VLC Playlist is Empty";
                CurrentContentDurationLabel.Content = "Add files to the VLC Playlist and press the Refresh button.";
                NextContentFilespecLabel.Text = string.Empty;
                NextContentDurationLabel.Content = string.Empty;
                GridCurrentRemaining.Visibility = System.Windows.Visibility.Hidden;
                RunStopButton.IsEnabled = false;
                RunStopButton.Content = "RUN";
            }
        }

        private async Task RunEndOfClipAction()
        {
            if ((bool)NextNoActionOption.IsChecked)
            {
                // Take no further action
            }
            else
            {
                // Increment the current clip index or reset to the beginning if the last clip has been played.
                if (currentClipIndex < _vlcPlayer.Playlist.Count - 1)
                {
                    currentClipIndex++;
                }
                else
                {
                    currentClipIndex = 0;
                }
                if ((bool)NextTake1Option.IsChecked)
                {
                    // Take 1, Preview 2 on ATEM
                    _atemSwitcher.Take1Preview2();
                }
                else if ((bool)NextTake2Option.IsChecked)
                {
                    // Take 2, Preview 2 on ATEM
                    _atemSwitcher.Take2Preview1();
                }
            }

            UpdatePlaybackDisplay();

            // If the user wants to autostart the next clip do that,
            // but not if the current clip index is now 0, because that 
            // means we hit the end of the playlist before coming here.
            // Don't automatically loop around to the beginning and
            // start playing it.  (OK to cue up, not to actually play it.)
            if ((bool)NextClipOption.IsChecked && currentClipIndex > 0)
            {
                // Just start the next clip right now...
                RunStopButton_Click(this, new RoutedEventArgs());
            }

            // If we're not off to run another clip (or deliberately doing nothing) then cue up the next clip...
            if ((bool)NextTake1Option.IsChecked || (bool)NextTake2Option.IsChecked)
            {
                // Wait to be sure that we don't flash the next clip too soon (if the switch to ATEM is lagging)
                Thread.Sleep((int)Math.Floor(LocalConfiguration.Settings.VlcCountdownDelay * 1000));
                await CueUpNextClip();
            }
        }

        private async Task CueUpNextClip()
        {
            if (LocalConfiguration.Settings.CueNextVideo)
            {
                Track trackToRunNext = _vlcPlayer.GetTrackBySequence(currentClipIndex);
                if (trackToRunNext != null)
                {
                    await _vlcPlayer.CueUpTrack(trackToRunNext.ID);
                }
            }
        }

        private string TimeFromSeconds(int seconds)
        {
            TimeSpan ts = TimeSpan.FromSeconds((double)seconds);
            return ts.ToString(@"m\:ss");
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // Do an initial set of the display while async tasks percolate...
            UpdatePlaybackDisplay();
            SetPlaybackReadinessLedColour();

            LoadSettings();

            // Load the current options into the Options tab...
            ShowOptions();

            // Connect to the ATEM Switcher...
            ConnectToAtem();

            // Initialize the VLC player
            await ConnectToVlc();

            // Run refresh on the Playback tab to show what's what...
            await RefreshPlaylist();
        }

        private void ShowOptions()
        {
            AtemIpAddressTextBox.Text = LocalConfiguration.Settings.AtemIpAddress;
            AtemInput1NameTextBox.Text = LocalConfiguration.Settings.Input1Name;
            AtemInput2NameTextBox.Text = LocalConfiguration.Settings.Input2Name;
            AtemInputClipNameTextBox.Text = LocalConfiguration.Settings.InputClipName;
            AtemSpoolupDelayTextBox.Text = LocalConfiguration.Settings.SpoolupDelay.ToString(_singleDecimalFormat);

            VlcBaseUriTextBox.Text = LocalConfiguration.Settings.VlcBaseUri;
            VlcCredentialsTextBox.Password = LocalConfiguration.Settings.VlcApiCreds;
            VlcCountdownDelayTextBox.Text = LocalConfiguration.Settings.VlcCountdownDelay.ToString(_singleDecimalFormat);

            CountdownWarningTextBox.Text = LocalConfiguration.Settings.CountdownWarning.ToString();
            CueNextVideoCheckbox.IsChecked = LocalConfiguration.Settings.CueNextVideo;
        }

        private async void Heartbeat_Tick(object sender, EventArgs e)
        {
            // Calculate about how much time we think is remaining and update the remaining time display accordingly...
            TimeSpan remaining = expectedTrackCompletion - DateTime.Now;
            int secondsToGo = (int)remaining.TotalSeconds;
            if (secondsToGo > 0)
            {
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
                CurrentRemainingLabel.Content = "0:00";
                _heartbeat.Stop();

                CurrentRemainingLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);
                CurrentRemainingCaptionLabel.Foreground = AppResources.DefinedColour(AppResources.StaticResource.BrightForegroundBrush);

                // Stop playing the current clip...
                await _vlcPlayer.StopPlayback();

                // Keep trying until the playback actually stops...
                while (_vlcPlayer.LatestPlayHeadStatus.StatusCode == PlayHeadStatus.Status.Playing)
                {
                    await _vlcPlayer.CheckPlayHeadStatus();
                    Thread.Sleep(100);
                }

                await RunEndOfClipAction();
            }
        }

        private async void SetClipIndexButton_Click(object sender, RoutedEventArgs e)
        {
            if (int.TryParse(SetClipIndexTextBox.Text, out int iSetIndex))
            {
                if (iSetIndex > 0 && iSetIndex <= _vlcPlayer.Playlist.Count)
                {
                    currentClipIndex = iSetIndex - 1;
                    await CueUpNextClip();
                    UpdatePlaybackDisplay();
                }
            }
        }

        private async void ApplyOptionsButton_Click(object sender, RoutedEventArgs e)
        {
            bool atemReconnectRequired = false;     // Or at least the API object needs to be re-initialized.
            bool vlcReconnectRequired = false;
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

            if (VlcBaseUriTextBox.Text != LocalConfiguration.Settings.VlcBaseUri)
            {
                LocalConfiguration.Settings.VlcBaseUri = VlcBaseUriTextBox.Text;
                vlcReconnectRequired = true;
            }
            if (VlcCredentialsTextBox.Password != LocalConfiguration.Settings.VlcApiCreds)
            {
                LocalConfiguration.Settings.VlcApiCreds = VlcCredentialsTextBox.Password;
                vlcReconnectRequired = true;
            }
            if (VlcCountdownDelayTextBox.Text != LocalConfiguration.Settings.VlcCountdownDelay.ToString(_singleDecimalFormat))
            {
                if (double.TryParse(VlcCountdownDelayTextBox.Text, out double vlcCountDownDelay))
                {
                    LocalConfiguration.Settings.VlcCountdownDelay = vlcCountDownDelay;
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

            if (anySettingChanged || atemReconnectRequired || vlcReconnectRequired)
            {
                // Save settings changes...
                LocalConfiguration.Save();

                // Reconnect to APIs if required...
                if (atemReconnectRequired)
                {
                    ConnectToAtem();
                }
                if (vlcReconnectRequired)
                {
                    // Re-initialize the VLC player
                    await ConnectToVlc();
                    await RefreshPlaylist();
                }
            }
        }

        private void SetClipIndexTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            bool inputIsValid = false;

            if (SetClipIndexButton != null)
            {
                if (int.TryParse(SetClipIndexTextBox.Text, out int iSetIndex))
                {
                    if (iSetIndex > 0 && iSetIndex <= _vlcPlayer.Playlist.Count)
                    {
                        inputIsValid = true;
                    }
                }
                SetClipIndexButton.IsEnabled = inputIsValid;
            }
        }
        
        private void SetPlaybackReadinessLedColour()
        {
            // Assume the worst and test for the best...
            LightEmittingDiode.ColourOptions statusColour = LightEmittingDiode.ColourOptions.Red;
            if (_atemSwitcher != null
                && _vlcPlayer != null
                && _atemSwitcher.IsReady 
                && _atemSwitcher.InputClipReady
                && VlcPlayerStatusLed.SelectedColour == LightEmittingDiode.ColourOptions.Green  // async so go by last result
                && _vlcPlayer.Playlist.Count > 0)
            {
                statusColour = LightEmittingDiode.ColourOptions.Yellow;
                if (_atemSwitcher.Input1Ready 
                    && _atemSwitcher.Input2Ready)
                {
                    statusColour = LightEmittingDiode.ColourOptions.Green;
                }
            }

            PlayListStatusLed.SelectedColour = statusColour;
        }
    }
}
