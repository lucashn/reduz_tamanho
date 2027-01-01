# ReduzTamanho

Aplicativo nativo do Windows que adiciona opções ao menu de contexto para:

- **Reduzir tamanho do vídeo** (arquivos de vídeo) — ideal para diminuir o tamanho de gravações de apresentações de banda feitas em celulares, mantendo o áudio original.
- **Converter WAV para MP3** (arquivos `.wav`) — converte gravações WAV para MP3 mantendo os nomes originais.

## Como usar

1. Execute **`ReduzTamanho.exe`** diretamente.
2. Clique em **"Instalar no Menu"** (não precisa de permissão de administrador).
3. Opcional: clique em **"Baixar FFmpeg"** para já deixar o motor de conversão pronto para uso offline. Se pular este passo, ele será baixado automaticamente na primeira conversão.
4. No Windows Explorer, clique com o botão direito em um ou mais vídeos ou arquivos `.wav`:
   - **Windows 11**: clique em *"Mostrar mais opções"* (ou use `Shift + botão direito`).
   - Escolha **"Reduzir tamanho do vídeo"** (para vídeos) ou **"Converter WAV para MP3"** (para `.wav`).
5. Selecione uma das duas opções:
   - **Vídeos**:
     - **Redução Padrão**: até **1080p** (sem ampliar), FPS e áudio originais, H.264 MP4 (`CRF 24`). Salva como `nome_reducao_padrao.mp4`.
     - **Redução Agressiva**: até **720p** (sem ampliar), máx. **30 fps**, áudio original, H.264 MP4 (`CRF 28`). Salva como `nome_reducao_agressiva.mp4`.
   - **WAV para MP3**:
     - **Melhor Qualidade**: MP3 **320 kbps** (`libmp3lame`), máxima fidelidade para guardar e ouvir. Salva como `nome.mp3`.
     - **Mais Leve**: MP3 **128 kbps** (`libmp3lame`), bem leve para compartilhar no WhatsApp. Salva como `nome.mp3`.
6. Ao terminar, a janela exibe o resumo da economia (`original → reduzido`) com botões **"Abrir pasta"** e **"Fechar"**.

> **O arquivo original nunca é alterado ou apagado — sempre é criado um novo arquivo.** Se já existir um arquivo com o mesmo nome, o programa numera automaticamente (`(2)`, `(3)`, etc.).

## Detalhes técnicos

- **Menu de contexto (Windows 11)**:
  - Vídeos: registrado em `HKCU\Software\Classes\*\shell\ReduzTamanho` com filtro `AppliesTo` para extensões de vídeo (`.mp4`, `.mov`, `.mkv`, `.avi`, `.wmv`, `.webm`, `.m4v`, `.3gp`, `.3g2`, `.mts`, `.m2ts`, `.ts`, `.flv`, `.mpg`, `.mpeg`, `.vob`, `.ogv`), garantindo exibição mesmo quando o player padrão é um app da Microsoft Store (como o Media Player do Windows 11).
  - WAV: registrado em `HKCU\Software\Classes\*\shell\ReduzTamanhoWav` com filtro `AppliesTo` para `.wav`.
- **Formato de saída (vídeo)**: MP4 com vídeo H.264 (`libx264`, `yuv420p`, `faststart`) para máxima compatibilidade com WhatsApp, Android, iPhone, Windows e TVs.
- **Vídeos verticais e horizontais**: o redimensionamento limita sempre o *lado menor* (`1080` ou `720`), respeitando a orientação original de vídeos gravados no celular.
- **Áudio em vídeos**: copiado sem reprocessar (`-c:a copy`) sempre que o codec for compatível com MP4 (`aac`, `mp3`, `ac3`, `eac3`, `alac`). Caso o vídeo original use um codec incompatível com MP4 (ou falhe na cópia), converte automaticamente para AAC 192 kbps.
- **Áudio WAV → MP3**: usa `libmp3lame` (320 kbps ou 128 kbps), preserva metadados (`-map_metadata 0 -id3v2_version 3`) e mantém o nome original trocando apenas a extensão para `.mp3`.
- **Fila de múltiplos arquivos**: selecionar vários vídeos ou vários arquivos `.wav` no Explorer agrupa todos em uma única janela e processa um por vez.
- **Offline e portátil**:
  - O FFmpeg é baixado uma única vez para `%LOCALAPPDATA%\ReduzTamanho\ffmpeg\`.
  - Se quiser levar para outro PC sem internet, copie `ffmpeg.exe` e `ffprobe.exe` para uma pasta `ffmpeg\` ao lado de `ReduzTamanho.exe`.

## Linha de comando (opcional)

- `ReduzTamanho.exe --install` — instala os atalhos no menu de contexto.
- `ReduzTamanho.exe --uninstall` — remove os atalhos do menu de contexto.
- `ReduzTamanho.exe --status` — mostra o status do menu e do FFmpeg.

## Recompilar

Requer apenas o PowerShell e o .NET Framework 4.x já embutido no Windows:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

O executável é gerado em `dist\ReduzTamanho.exe`.

## Licença

Este projeto é licenciado sob a **GNU General Public License v3.0 (GPL-3.0)**. Consulte o arquivo [LICENSE](LICENSE) para mais detalhes.
