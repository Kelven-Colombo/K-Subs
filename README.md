# K-Subs

Baixa legendas em **português do Brasil** do acervo do [OpenSubtitles](https://www.opensubtitles.org/pb) direto do **clique direito** no arquivo de vídeo, escolhe a que melhor combina com aquele arquivo e já salva com o nome certo (`Filme.mkv` → `Filme.srt`).

- Um único `.exe` de ~230 KB, sem instalar nada (usa o .NET Framework 4.8, que já vem no Windows 10/11).
- Interface em WPF com tema claro, escuro ou do sistema (botão no pé do menu ou em Configurações), nítida em qualquer escala de tela.
- Não pede administrador: tudo fica no perfil do usuário.

## Download

Baixe o **KSubs.exe** do [Release mais recente](https://github.com/Kelven-Colombo/K-Subs/releases/latest). Ele é compilado e publicado automaticamente a cada atualização do código.

> O Windows SmartScreen pode avisar na primeira vez, porque o .exe não tem assinatura digital: clique em **Mais informações → Executar assim mesmo**.

## Como usar

1. Rode `KSubs.exe`, cole sua **API Key** do OpenSubtitles em **Configurações** e instale no menu de contexto.
2. Clique com o botão direito num vídeo → **K-Subs**:
   - **Baixar a melhor legenda**: busca, escolhe sozinho e salva.
   - **Escolher a legenda...**: mostra a lista ordenada, com busca e filtros, para você escolher.
   - **Abrir o K-Subs**
3. Vários vídeos selecionados (ou o clique direito numa **pasta**, ou no fundo de uma pasta aberta → **K-Subs → Baixar as legendas da pasta**) caem numa janela só, que baixa a melhor legenda de cada um.

### Em lote

- Pastas são lidas com as subpastas (temporadas). Trechos de amostra (`sample`) ficam de fora.
- Por padrão pula os vídeos que já têm legenda no idioma, para não gastar download.
- Cada vídeo mostra o resultado: hash exato, *conferir sincronia*, já tinha, sem legenda no site ou erro. **Escolher...** abre a lista completa daquele vídeo.
- Se faltarem downloads no dia para todos, ele avisa antes de começar; ao chegar no limite, para e deixa o resto para depois.
- Na tela inicial: arraste uma pasta ou vários vídeos, ou use **Pasta inteira...**.

### Tela inicial

Abrindo o K-Subs pelo menu Iniciar:

- **Buscar**: escolha (ou arraste) um vídeo, ou busque só pelo título, com temporada/episódio ou ano. Sem vídeo, a legenda é salva onde você escolher.
- **Idioma da legenda**: português (Brasil) por padrão; dá para trocar na busca ou definir o padrão (inglês, espanhol, francês e outros 11).
- **Filtros**: texto, só hash exato, só confiáveis, sem IA/tradução automática, sem "para surdos"; ordenar por compatibilidade, downloads, nota ou data.
- **Histórico**: últimas legendas baixadas, com *Mostrar na pasta* e *Trocar legenda*.
- **Configurações**: conta, idioma padrão, nome do arquivo, codificação e o menu de contexto.
- **Menu lateral**: dá para recolher só nos ícones; o K-Subs lembra a escolha e o tema.

> No Windows 11 o item fica em **Mostrar mais opções** (ou segure **Shift** ao clicar com o botão direito).

### API Key (grátis)

1. Crie uma conta em [opensubtitles.com](https://www.opensubtitles.com) (é o mesmo acervo do opensubtitles.org).
2. Em [API Consumers](https://www.opensubtitles.com/pt-BR/consumers), clique em **New consumer** e copie a **API Key**.

| Conta | Downloads por dia |
|---|---|
| Sem login (só API Key) | 5 |
| Conta grátis (usuário e senha nas configurações) | 20 |
| VIP | 1000 |

## Como ele escolhe a melhor legenda

1. **Hash do arquivo** (o mesmo do OpenSubtitles): se alguém enviou uma legenda para esse release exato, ela vem primeiro e é garantia de sincronia.
2. Busca pelo **título** extraído do nome (com temporada/episódio em séries ou ano em filmes) para ter alternativas. Arquivos tipo `S02E04.mkv` usam o nome da pasta (`Breaking Bad\Season 2\`).
3. Cada legenda recebe pontos por: mesmo release (nome parecido), mesmo grupo (`-NTb`, `-RARBG`...), mesma fonte (BluRay/WEB/HDTV), resolução, enviador confiável, downloads e nota. Perdem pontos: tradução por IA ou automática, "para surdos" (opcional), só partes estrangeiras, várias partes (CD1/CD2), português de Portugal. Episódio errado é descartado.

Se a legenda baixada não bateu pelo hash, a janela avisa para conferir a sincronia e fica aberta. Dá para escolher outra na lista.

## Opções

- Nome `Filme.srt` (padrão, funciona em TVs) ou `Filme.pt-BR.srt` (bom para Plex/Jellyfin). Outros idiomas sempre levam o sufixo (`Filme.en.srt`).
- Codificação: UTF-8 com BOM (padrão), UTF-8 sem BOM ou ANSI/Windows-1252 para TVs e players antigos.
- Se já existir uma legenda com o mesmo nome, ela é guardada como `.srt.bak`.

Configurações em `%APPDATA%\KSubs\config.json`. A senha é criptografada com DPAPI e só o seu usuário do Windows consegue ler.

## Linha de comando

```
KSubs.exe                         abre a tela inicial
KSubs.exe "video.mkv"             baixa a melhor legenda
KSubs.exe --escolher "video.mkv"  mostra a lista
KSubs.exe --lote "pasta" [...]    baixa em lote (arquivos e pastas)
KSubs.exe --instalar [--silencioso]
KSubs.exe --desinstalar
```

## Compilar

Precisa do .NET SDK (8 ou superior):

```powershell
.\build.ps1        # gera dist\KSubs.exe
```

Para publicar uma versão nova, aumente o `<Version>` no `KSubs.csproj`. Cada push na `main` compila no GitHub Actions e atualiza o Release dessa versão.

## Desinstalar

Pelo **Configurações do Windows → Aplicativos instalados → K-Subs**, ou `KSubs.exe --desinstalar`.
