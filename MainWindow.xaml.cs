
using System;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

using CatJamDesktop.Audio;
using Microsoft.Web.WebView2.Core;

namespace CatJamDesktop;

public partial class MainWindow : Window
{
    // ==========================================
    // CONTROLE DA JANELA
    // ==========================================

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(
        IntPtr hWnd,
        uint Msg,
        IntPtr wParam,
        IntPtr lParam
    );

    private const uint WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION = 2;


    // ==========================================
    // CAPTURA DE ÁUDIO E DETECTOR DE BPM
    // ==========================================

    private AudioCapture? _audioCapture;
    private BeatDetector? _beatDetector;

    private const double OriginalVideoBpm = 135.48;

    private double _lastAppliedBpm = double.NaN;

    private readonly string _audioLogPath = Path.Combine(
        Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData
        ),
        "CatJamDesktop",
        "audio-test.log"
    );

    private readonly object _audioLogLock = new();


    // ==========================================
    // CONSTRUTOR
    // ==========================================

    public MainWindow()
    {
        InitializeComponent();

        Loaded += Window_Loaded;

        Closed += (_, _) =>
        {
            _audioCapture?.Dispose();
        };
    }


    // ==========================================
    // INICIALIZAÇÃO DO PROGRAMA
    // ==========================================

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            CatView.DefaultBackgroundColor =
                System.Drawing.Color.Transparent;

            // Guarda os dados do WebView2 em %LocalAppData%, pois a pasta do programa
            // (Program Files) nao permite escrita para usuarios comuns.
            string userDataFolder = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData
                ),
                "CatJamDesktop",
                "WebView2"
            );

            var webViewEnvironment = await CoreWebView2Environment.CreateAsync(
                null,
                userDataFolder
            );

            await CatView.EnsureCoreWebView2Async(webViewEnvironment);

            string assetsPath = Path.Combine(
                AppContext.BaseDirectory,
                "Assets"
            );

            CatView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "catjam.local",
                assetsPath,
                CoreWebView2HostResourceAccessKind.Allow
            );

            CatView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            CatView.CoreWebView2.Settings.IsZoomControlEnabled = false;


            // ==========================================
            // RECEBE COMANDOS DO JAVASCRIPT
            // ==========================================

            CatView.CoreWebView2.WebMessageReceived += (_, args) =>
            {
                string message = args.TryGetWebMessageAsString();

                if (message == "drag")
                {
                    StartWindowDrag();
                }
                else if (message == "close")
                {
                    Close();
                }
                else if (message == "resize:up")
                {
                    ResizeCat(20);
                }
                else if (message == "resize:down")
                {
                    ResizeCat(-20);
                }
            };


            // ==========================================
            // HTML E ANIMAÇÃO DO GATO
            // ==========================================

            string html = """
            <!DOCTYPE html>
            <html>
            <head>
                <meta charset="UTF-8">

                <style>
                    * {
                        margin: 0;
                        padding: 0;
                        box-sizing: border-box;
                    }

                    html, body {
                        width: 100%;
                        height: 100%;
                        overflow: hidden;
                        background: transparent;
                    }

                    body {
                        cursor: grab;
                    }

                    video {
                        width: 100%;
                        height: 100%;
                        object-fit: contain;
                        display: block;
                        pointer-events: none;
                    }
                </style>
            </head>

            <body>

                <video id="cat"
                       autoplay
                       muted
                       loop
                       playsinline>

                    <source
                        src="https://catjam.local/catjam.webm"
                        type="video/webm">

                </video>

                <script>
                    const cat = document.getElementById("cat");

                    cat.play().catch(console.error);


                    // ======================================
                    // SINCRONIZAÇÃO COM O BPM
                    // ======================================

                    let speedAnimation = 0;

                    function setBpm(bpm) {

                        if (!Number.isFinite(bpm) || bpm <= 0) {
                            return;
                        }

                        // Calcula a velocidade em relação
                        // ao BPM original do vídeo.

                        const targetRate = Math.max(
                            0.25,
                            Math.min(2.0, bpm / 135.48)
                        );

                        // Cancela uma transição anterior.
                        if (speedAnimation) {
                            cancelAnimationFrame(speedAnimation);
                        }

                        const startRate = cat.playbackRate;
                        const startTime = performance.now();
                        const duration = 700;

                        function animate(now) {

                            const elapsed = now - startTime;

                            const progress = Math.min(
                                elapsed / duration,
                                1
                            );

                            // Transição suave.
                            const eased =
                                progress * progress *
                                (3 - 2 * progress);

                            cat.playbackRate =
                                startRate +
                                (targetRate - startRate) * eased;

                            if (progress < 1) {
                                speedAnimation =
                                    requestAnimationFrame(animate);
                            } else {
                                speedAnimation = 0;
                            }
                        }

                        speedAnimation =
                            requestAnimationFrame(animate);
                    }


                    // Recebe o BPM enviado pelo C#.
                    chrome.webview.addEventListener(
                        "message",
                        (event) => {

                            const message = event.data;

                            if (
                                typeof message === "string" &&
                                message.startsWith("bpm:")
                            ) {
                                const bpm = Number(
                                    message.substring(4)
                                );

                                setBpm(bpm);
                            }
                        }
                    );


                    // ======================================
                    // CONTROLES DO GATO
                    // ======================================

                    document.addEventListener("pointerdown", (event) => {

                        if (event.button === 0) {
                            chrome.webview.postMessage("drag");
                        }

                        if (event.button === 2) {
                            chrome.webview.postMessage("close");
                        }
                    });


                    document.addEventListener("contextmenu", (event) => {
                        event.preventDefault();
                    });


                    document.addEventListener("wheel", (event) => {

                        event.preventDefault();

                        if (event.deltaY < 0) {
                            chrome.webview.postMessage("resize:up");
                        } else if (event.deltaY > 0) {
                            chrome.webview.postMessage("resize:down");
                        }

                    }, { passive: false });


                    document.addEventListener("keydown", (event) => {

                        if (event.key === "Escape") {
                            chrome.webview.postMessage("close");
                        }

                    });

                </script>

            </body>
            </html>
            """;

            CatView.NavigateToString(html);


            // ==========================================
            // INICIA A CAPTURA DE ÁUDIO
            // ==========================================

            StartAudioTest();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Não foi possível iniciar o Cat Jam:\n\n" + ex.Message,
                "Cat Jam Desktop",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );

            Close();
        }
    }


    // ==========================================
    // ARRASTAR A JANELA
    // ==========================================

    private void StartWindowDrag()
    {
        ReleaseCapture();

        SendMessage(
            new WindowInteropHelper(this).Handle,
            WM_NCLBUTTONDOWN,
            (IntPtr)HTCAPTION,
            IntPtr.Zero
        );
    }


    // ==========================================
    // REDIMENSIONAR O GATO
    // ==========================================

    private void ResizeCat(double amount)
    {
        double newSize = Math.Clamp(Width + amount, 120, 800);

        Width = newSize;
        Height = newSize;
    }


    // ==========================================
    // TESTE DE CAPTURA DE ÁUDIO
    // ==========================================

    private void StartAudioTest()
    {
        try
        {
            Directory.CreateDirectory(
                Path.GetDirectoryName(_audioLogPath)!
            );

            File.WriteAllText(
                _audioLogPath,
                $"Teste de áudio iniciado: {DateTime.Now}\n"
            );

            _beatDetector = new BeatDetector();

            _beatDetector.Diagnostic += message =>
            {
                LogAudio(message);
            };

            var capture = new AudioCapture();

            _audioCapture = capture;


            // Envia as amostras para o detector.
            capture.SamplesAvailable += samples =>
            {
                _beatDetector?.ProcessSamples(
                    samples,
                    capture.SampleRate
                );
            };


            // ==========================================
            // SINCRONIZA O BPM COM O VÍDEO
            // ==========================================

            _beatDetector.BeatDetected += beat =>
            {
                if (!beat.Bpm.HasValue)
                    return;

                double bpm = beat.Bpm.Value;

                if (bpm <= 0)
                    return;

                // Evita enviar atualizações repetidas.
                if (!double.IsNaN(_lastAppliedBpm) &&
                    Math.Abs(bpm - _lastAppliedBpm) < 0.5)
                {
                    return;
                }

                _lastAppliedBpm = bpm;

                double playbackRate = bpm / OriginalVideoBpm;

                LogAudio(
                    $"SINCRONIZAÇÃO | BPM: {bpm:F1} | " +
                    $"Velocidade do vídeo: {playbackRate:F3}x"
                );

                string message =
                    "bpm:" + bpm.ToString(
                        "F1",
                        CultureInfo.InvariantCulture
                    );

                // WebView2 precisa receber a mensagem
                // pela thread da interface.
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (CatView.CoreWebView2 != null)
                    {
                        CatView.CoreWebView2.PostWebMessageAsString(
                            message
                        );
                    }
                }));
            };


            // Registra possíveis erros de captura.
            capture.CaptureStopped += exception =>
            {
                if (exception != null)
                {
                    LogAudio("ERRO NA CAPTURA: " + exception);
                }
                else
                {
                    LogAudio("Captura encerrada.");
                }
            };


            // Começa a escutar o áudio.
            capture.Start();

            LogAudio(
                $"Captura iniciada | " +
                $"Frequência: {capture.SampleRate} Hz | " +
                $"Canais: {capture.Channels} | " +
                $"Formato: {capture.Format}"
            );
        }
        catch (Exception ex)
        {
            LogAudio("ERRO AO INICIAR: " + ex);

            MessageBox.Show(
                "Não foi possível iniciar a captura de áudio:\n\n" + ex.Message,
                "Cat Jam Desktop - Áudio",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
        }
    }


    // ==========================================
    // REGISTRO DE DIAGNÓSTICOS
    // ==========================================

    private void LogAudio(string message)
    {
        lock (_audioLogLock)
        {
            File.AppendAllText(
                _audioLogPath,
                $"[{DateTime.Now:HH:mm:ss.fff}] " +
                $"{message}{Environment.NewLine}"
            );
        }
    }
}
