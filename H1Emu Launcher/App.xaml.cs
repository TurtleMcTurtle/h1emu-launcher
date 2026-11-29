using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using H1Emu_Launcher.Classes;

namespace H1Emu_Launcher
{
    public partial class App
    {
        private static Mutex singleInstanceMutex;

        private void ApplicationStartup(object sender, StartupEventArgs e)
        {
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            // Only allow one instance, two downloads or patches at once would corrupt the game files
            singleInstanceMutex = new Mutex(true, "H1EmuLauncherSingleInstance", out bool isFirstInstance);
            if (!isFirstInstance)
            {
                CustomMessageBox.Show(FindResource("item301").ToString());
                Environment.Exit(0);
            }

            // Lower the framerate of animations otherwise GPU usage is high
            Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata { DefaultValue = 60 });

            new LauncherWindow().Show();
        }

        private void TextBoxContextMenuPasteClick(object sender, RoutedEventArgs e)
        {
            try
            {
                MenuItem menuItem = (MenuItem)sender;
                ContextMenu contextMenu = (ContextMenu)menuItem.Parent;
                UIElement box = contextMenu.PlacementTarget;
                ApplicationCommands.Paste.Execute(null, box);
            }
            catch (Exception ex)
            {
                CustomMessageBox.Show($"{FindResource("item220")} \"{ex.Message}\".");
            }
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception exception = e.ExceptionObject as Exception;
            CustomMessageBox.Show($"An unhandled exception occurred: \"{exception.Message}\".\n\nStack trace: \"{exception.StackTrace?.Split(Environment.NewLine).First().Trim()}\".\n\nThe launcher will now close.", LauncherWindow.launcherInstance);
            Environment.Exit(1);
        }
    }
}
