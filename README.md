# ReduzTamanho

Aplicativo nativo do Windows (executável único, sem dependências externas) que adiciona a opção **"Reduzir tamanho do vídeo"** ao menu de contexto para arquivos de vídeo. Ideal para diminuir o tamanho de gravações de apresentações de banda feitas em celulares, mantendo o áudio original.

## Como usar

1. Execute **`dist\ReduzTamanho.exe`** diretamente (sem argumentos).
2. Clique em **"Instalar no Menu"** (não precisa de permissão de administrador — usa apenas `HKCU`).
3. Opcional: clique em **"Baixar FFmpeg"** para já deixar o motor de conversão pronto para uso offline. Se pular este passo, ele será baixado automaticamente na primeira conversão.
4. No Windows Explorer, clique com o botão direito em um ou mais vídeos:
   - **Windows 11**: clique em *"Mostrar mais opções"* (ou use `Shift + botão direito`).
   - Escolha **"Reduzir tamanho do vídeo"**.
5. Selecione uma das duas opções:
   - **Redução Padrão**: até **1080p** (sem ampliar), FPS e áudio originais, H.264 MP4 (`CRF 24`). Salva como `nome_reducao_padrao.mp4`.
   - **Redução Agressiva**: até **720p** (sem ampliar), máx. **30 fps**, áudio original, H.264 MP4 (`CRF 28`). Salva como `nome_reducao_agressiva.mp4`.
6. Ao terminar, a janela exibe o resumo da economia (`original → reduzido`) com botões **"Abrir pasta"** e **"Fechar"**.

> **O arquivo original nunca é alterado ou apagado — sempre é criada uma cópia reduzida.** Se já existir um arquivo com o mesmo nome, o programa numera automaticamente (`(2)`, `(3)`, etc.).

## Detalhes técnicos

- **Menu de contexto (Windows 11)**: registrado em `HKCU\Software\Classes\*\shell\ReduzTamanho` com filtro `AppliesTo` para extensões de vídeo (`.mp4`, `.mov`, `.mkv`, `.avi`, `.wmv`, `.webm`, `.m4v`, `.3gp`, `.3g2`, `.mts`, `.m2ts`, `.ts`, `.flv`, `.mpg`, `.mpeg`, `.vob`, `.ogv`), garantindo exibição mesmo quando o player padrão é um app da Microsoft Store (como o Media Player do Windows 11).
- **Formato de saída**: MP4 com vídeo H.264 (`libx264`, `yuv420p`, `faststart`) para máxima compatibilidade com WhatsApp, Android, iPhone, Windows e TVs.
- **Vídeos verticais e horizontais**: o redimensionamento limita sempre o *lado menor* (`1080` ou `720`), respeitando a orientação original de vídeos gravados no celular.
- **Áudio**: copiado sem reprocessar (`-c:a copy`) sempre que o codec for compatível com MP4 (`aac`, `mp3`, `ac3`, `eac3`, `alac`). Caso o vídeo original use um codec incompatível com MP4 (ou falhe na cópia), converte automaticamente para AAC 192 kbps.
- **Fila de múltiplos arquivos**: selecionar vários vídeos no Explorer agrupa todos em uma única janela e processa um por vez.
- **Offline e portátil**:
  - O FFmpeg é baixado uma única vez para `%LOCALAPPDATA%\ReduzTamanho\ffmpeg\`.
  - Se quiser levar para outro PC sem internet, copie `ffmpeg.exe` e `ffprobe.exe` para uma pasta `ffmpeg\` ao lado de `ReduzTamanho.exe`.

## Linha de comando (opcional)

- `ReduzTamanho.exe --install` — instala no menu de contexto.
- `ReduzTamanho.exe --uninstall` — remove do menu de contexto.
- `ReduzTamanho.exe --status` — mostra o status do menu e do FFmpeg.

## Recompilar

Requer apenas o PowerShell e o .NET Framework 4.x já embutido no Windows:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

O executável é gerado em `dist\ReduzTamanho.exe`.

## Licença

Este projeto é licenciado sob a **GNU General Public License v3.0 (GPL-3.0)**. Consulte o arquivo [LICENSE](LICENSE) para mais detalhes.
