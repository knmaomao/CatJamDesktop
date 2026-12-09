
using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace CatJamDesktop;

public partial class App : Application
{
    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CatJamDesktop",
        "startup.log"
    );

    public App()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);

        DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainException;
        TaskScheduler.UnobservedTaskException += OnTaskException;

        Log("Inicializando aplicação...");
    }

    private static void Log(string message)
    {
        File.AppendAllText(
            LogPath,
            $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}"
        );
    }

    private void OnDispatcherException(
        object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        Log("ERRO WPF:\n" + e.Exception);

        MessageBox.Show(
            e.Exception.ToString(),
            "Cat Jam Desktop - Erro",
            MessageBoxButton.OK,
            MessageBoxImage.Error
        );

        e.Handled = true;
        Shutdown();
    }

    private static void OnDomainException(
        object sender,
        UnhandledExceptionEventArgs e)
    {
        Log("ERRO FATAL:\n" + e.ExceptionObject);
    }

    private static void OnTaskException(
        object? sender,
        UnobservedTaskExceptionEventArgs e)
    {
        Log("ERRO TASK:\n" + e.Exception);
        e.SetObserved();
    }
}
