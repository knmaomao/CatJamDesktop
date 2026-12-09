# 🐱 CatJamDesktop

Um overlay transparente para Windows do clássico meme **CatJam** que captura o áudio do sistema em tempo real, detecta o ritmo (BPM) e sincroniza a velocidade da animação com a música que está tocando no seu PC (Spotify, navegador, players locais, etc.).

![Plataforma](https://img.shields.io/badge/Plataforma-Windows%2010%2F11-0078D6?style=flat-square&logo=windows)
![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet)
![Licença](https://img.shields.io/badge/Licen%C3%A7a-MIT-green?style=flat-square)

---

## ✨ Funcionalidades

* **Sincronização de BPM em tempo real:** Analisa a saída de áudio do Windows via loopback (WASAPI) e ajusta a velocidade do vídeo dinamicamente conforme a batida da música.
* **Overlay transparente e leve:** Fica sobreposto na área de trabalho sem atrapalhar o uso de outros programas ou jogos.
* **Compatível com qualquer player:** Funciona com Spotify, YouTube, SoundCloud, players locais e qualquer fonte de áudio do sistema.

---

## 📥 Instalação (Recomendado)

Para apenas instalar e usar sem precisar compilar o código:

1. Acesse a página de **[Releases](https://github.com/MAOMA0KAN/CatJamDesktop/releases/latest)**.
2. Baixe o arquivo instalador `.exe` da versão mais recente.
3. Execute o instalador e siga as instruções na tela.

### Requisitos
* Windows 10 (build 17763 ou superior) ou Windows 11.
* [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/pt-br/microsoft-edge/webview2/) (já vem pré-instalado na maioria dos sistemas Windows 10/11 atualizados).

---

## 🛠️ Tecnologias Utilizadas

* **C# / WPF (.NET 10)** — Interface gráfica e gerenciamento da janela transparente.
* **NAudio** — Captura de áudio em loopback (WASAPI) e processamento de batidas.
* **Microsoft WebView2** — Renderização fluida do vídeo em `.webm` com canal alfa (transparência).
* **Inno Setup** — Empacotamento e criação do instalador para Windows.

---

## 💻 Como Compilar o Código-Fonte

Se quiser modificar ou compilar o projeto por conta própria:

1. Certifique-se de ter o **[.NET 10 SDK](https://dotnet.microsoft.com/download)** instalado.
2. Clone o repositório:
   ```bash
   git clone [https://github.com/MAOMA0KAN/CatJamDesktop.git](https://github.com/MAOMA0KAN/CatJamDesktop.git)
   cd CatJamDesktop