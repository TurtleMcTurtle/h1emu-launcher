using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using H1Emu_Launcher.Classes;

namespace H1Emu_Launcher
{
    public partial class LauncherWindow : Window
    {
        public static LauncherWindow launcherInstance;

        // Play and the game folder are locked while either of these is true
        private bool isLaunching;   // From pressing Play until the game closes or the launch fails
        private bool isDownloading; // From submitting the Steam login until the download ends

        // A selected folder without the game, where the next Steam sign in downloads it to
        public string DownloadFolder { get; private set; }

        public LauncherWindow()
        {
            InitializeComponent();
            launcherInstance = this;
            serverName.Text = ServerConfig.SERVER_NAME;

            // Used by the depot downloader to report the download speed
            ulong bytesReadLastUpdated = 0;
            ContentDownloader.downloadSpeedTimer.Elapsed += (s, e) =>
            {
                ulong difference = ContentDownloader.sizeDownloadedPublic - bytesReadLastUpdated;
                bytesReadLastUpdated = ContentDownloader.sizeDownloadedPublic;
                ContentDownloader.downloadSpeed = (float)difference / (1024 * 1024);
            };

            // Done before the window is shown so that it opens at the right size
            RefreshView();
        }

        // Only the Play button is needed when the game's location is known. Otherwise the player is
        // asked for its folder, or signs in to Steam to download it.
        private void RefreshView()
        {
            bool isGameKnown = DownloadFolder == null && GameInstall.IsGameFolder(Properties.Settings.Default.activeDirectory);
            setupPanel.Visibility = isGameKnown ? Visibility.Collapsed : Visibility.Visible;
            playButton.Visibility = isGameKnown ? Visibility.Visible : Visibility.Collapsed;

            if (DownloadFolder != null)
                folderBox.Text = DownloadFolder;
            else
                folderBox.SetResourceReference(TextBox.TextProperty, "item304");

            downloadFolderNote.Visibility = DownloadFolder != null ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ChooseFolderClick(object sender, RoutedEventArgs e)
        {
            if (ChooseGameFolder())
                StartGame();
        }

        private void ChangeFolderClick(object sender, RoutedEventArgs e)
        {
            ChooseGameFolder();
        }

        // Saves the selected folder if it has the game, otherwise keeps it as the download location.
        // Returns true if it has the game.
        private bool ChooseGameFolder()
        {
            OpenFolderDialog dialog = new()
            {
                Title = FindResource("item51").ToString()
            };

            if (dialog.ShowDialog(this) != true)
                return false;

            try
            {
                if (GameInstall.IsGameFolder(dialog.FolderName))
                {
                    SaveGameFolder(dialog.FolderName);
                    RefreshView();
                    return true;
                }

                if (ConfirmDownloadFolder(dialog.FolderName))
                {
                    DownloadFolder = dialog.FolderName;
                    RefreshView();
                }
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"{FindResource("item142")} \"{ex.Message}\".", this);
            }

            return false;
        }

        // Asks before downloading into a folder that has other files in it
        public bool ConfirmDownloadFolder(string folder)
        {
            if (GameInstall.IsIncompleteDownload(folder) || Directory.GetFileSystemEntries(folder).Length == 0)
                return true;

            string message = FindResource("item89").ToString().Replace("\\n\\n", $"{Environment.NewLine}{Environment.NewLine}");
            return CustomMessageBox.Show(message, this, false, true, true) == MessageBoxResult.Yes;
        }

        public void SaveGameFolder(string folder)
        {
            DownloadFolder = null;
            Properties.Settings.Default.activeDirectory = folder;
            Properties.Settings.Default.Save();
        }

        private void SettingsButtonClick(object sender, RoutedEventArgs e)
        {
            openFolderMenuItem.IsEnabled = Directory.Exists(Properties.Settings.Default.activeDirectory);

            ContextMenu menu = settingsButton.ContextMenu;
            menu.PlacementTarget = settingsButton;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private void OpenFolderClick(object sender, RoutedEventArgs e)
        {
            if (!Directory.Exists(Properties.Settings.Default.activeDirectory))
                return;

            Process.Start(new ProcessStartInfo
            {
                FileName = Properties.Settings.Default.activeDirectory,
                UseShellExecute = true
            });
        }

        // Used once setup has provided the game
        public void StartGame()
        {
            LaunchClient(this, new RoutedEventArgs());
        }

        private async void LaunchClient(object sender, RoutedEventArgs e)
        {
            if (isDownloading)
                return;

            if (string.IsNullOrWhiteSpace(ServerConfig.SERVER_ADDRESS))
            {
                CustomMessageBox.Show(FindResource("item300").ToString(), this);
                return;
            }

            isLaunching = true;
            UpdateControls();
            playButton.SetResourceReference(ContentProperty, "item217");

            if (!CheckGameVersionAndPath(this))
            {
                ResetPlayButton();
                return;
            }

            try
            {
                // Check that the patch is the latest version and prevent playing if it could not be applied
                if (!await InstallPatchClass.InstallPatch())
                {
                    ResetPlayButton();
                    return;
                }

                // Kill any lingering processes to prevent bugs
                KillProcesses();

                string sessionId = $"{{\"sessionId\":\"{SessionKey.GetSessionId()}\",\"gameVersion\":2}}";

                // Launch game
                Process h1Process = new()
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = $"{Properties.Settings.Default.activeDirectory}\\H1Z1.exe",
                        Arguments = $"sessionid={sessionId} gamecrashurl={Info.GAME_CRASH_URL} server={ServerConfig.SERVER_ADDRESS}",
                        WindowStyle = ProcessWindowStyle.Normal,
                        WorkingDirectory = Properties.Settings.Default.activeDirectory,
                        UseShellExecute = true,
                        Verb = "runas"
                    },
                    EnableRaisingEvents = true
                };
                h1Process.Exited += (o, s) =>
                {
                    Dispatcher.Invoke(new Action(delegate
                    {
                        WindowState = WindowState.Normal;
                        Activate();
                        ResetPlayButton();
                    }));
                };
                h1Process.Start();

                WindowState = WindowState.Minimized;
            }
            catch (Exception ex)
            {
                ResetPlayButton();
                CustomMessageBox.Show($"{FindResource("item13")}\n\n{ex.GetType().Name}: \"{ex.Message}\".", this);
            }
        }

        // Returns false if a download is already running, they share state so only one can run at a time
        public bool TryStartDownload()
        {
            if (isDownloading)
                return false;

            isDownloading = true;
            UpdateControls();
            return true;
        }

        public void EndDownload()
        {
            isDownloading = false;
            UpdateControls();
            RefreshView();
        }

        private void UpdateControls()
        {
            bool isBusy = isLaunching || isDownloading;
            playButton.IsEnabled = !isBusy;

            // The patcher and downloader are using the game folder, so it can't be changed
            folderButton.IsEnabled = !isBusy;
            changeFolderMenuItem.IsEnabled = !isBusy;

            // Stays usable during a download so that it can be cancelled
            steamFramePanel.IsEnabled = !isLaunching;
        }

        private void ResetPlayButton()
        {
            isLaunching = false;
            UpdateControls();
            playButton.SetResourceReference(ContentProperty, "item8");
            RefreshView();
        }

        public static void KillProcesses()
        {
            string[] processNames = { "H1EmuVoiceClient", "H1Z1", "H1Z1_FP", "H1Z1_BE" };
            foreach (string name in processNames)
            {
                foreach (Process p in Process.GetProcessesByName(name))
                    p.Kill(true);
            }
        }

        // Checks the game right before patching, explaining any problem to the player
        public bool CheckGameVersionAndPath(Window callingWindow)
        {
            string gamePath = $"{Properties.Settings.Default.activeDirectory}\\h1z1.exe";
            Properties.Settings.Default.gameVersionString = string.Empty;

            if (!File.Exists(gamePath))
            {
                CustomMessageBox.Show($"{FindResource("item14")}\n\n{FindResource("item9")}", callingWindow);
                return false;
            }

            string hash;
            try
            {
                // Write access is requested so that a running game is caught before patching
                using FileStream fs = File.Open(gamePath, FileMode.Open);
                hash = GameInstall.GetGameHash(fs);
            }
            catch (IOException)
            {
                CustomMessageBox.Show(FindResource("item121").ToString().Replace("\\n\\n", $"{Environment.NewLine}{Environment.NewLine}"), callingWindow, true, false, false, true);
                return false;
            }
            catch (Exception e)
            {
                CustomMessageBox.Show($"{FindResource("item142")} \"{e.Message}\".", callingWindow);
                return false;
            }

            if (!GameInstall.IsSupportedHash(hash))
            {
                CustomMessageBox.Show(FindResource("item58").ToString().Replace("\\n\\n", $"{Environment.NewLine}{Environment.NewLine}"), callingWindow);
                return false;
            }

            Properties.Settings.Default.gameVersionString = "22dec2016";
            Properties.Settings.Default.Save();
            return true;
        }

        private void LauncherWindowClosed(object sender, EventArgs e)
        {
            Environment.Exit(0);
        }

        private void MoveWindow(object sender, MouseButtonEventArgs e)
        {
            DragMove();
        }

        private void CloseLauncher(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
