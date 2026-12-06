[README.md](https://github.com/user-attachments/files/35936732/README.md)
# Gest My PC

Painel local para **ler o PC**, **executar GitHub CLI + Vercel CLI** e **organizar pastas** — em duas formas que fazem o mesmo:

| Ficheiro | O que é | Precisa de |
| --- | --- | --- |
| `gestmypc.html` | Interface no browser: lê o ambiente, gera/copia comandos e o script de organização | qualquer browser |
| `gestmypc.exe` | Aplicação nativa (WinForms) que executa os comandos e mostra a saída | nada — duplo clique |
| `script\GestMyPC.ps1` | Motor em PowerShell, para linha de comandos e automação | PowerShell 5.1 |
| `fonte\` | Código do EXE e script de compilação | `csc.exe` do .NET Framework |

> O browser não pode executar `gh`, `vercel` nem mexer no disco. Por isso o HTML **gera** comandos;
> quem os executa é o `.exe` ou o `.ps1`.

## Estrutura

```
pc\
├── gestmypc.html              ← abre no browser (duplo clique)
├── gestmypc.exe               ← aplicação nativa (duplo clique)
├── css\gestmypc.css
├── js\gestmypc.js
├── script\GestMyPC.ps1        ← motor PowerShell (PC, gh, vercel, organizar)
├── fonte\
│   ├── GestMyPC.cs
│   ├── app.manifest
│   └── build.ps1
└── README.md
```

## Arranque rápido

**EXE:** duplo clique em `gestmypc.exe`. Cinco separadores:

1. **Este PC** — SO, CPU, RAM, uptime, IPv4, discos, top 15 processos; atalhos para Gestor de tarefas,
   Definições, pasta Temp, flush DNS e relatório `.txt`.
2. **GitHub CLI** — `gh --version`, `auth status`, `status`, repos, PRs, issues, releases, workflows,
   gists, utilizador e terminal interativo. Campo livre com prefixo `gh` obrigatório.
3. **Vercel CLI** — versão, `whoami`, equipas, projetos, deployments, env, domínios, link/pull e
   terminal. Campo livre com prefixo `vercel` obrigatório e pasta de trabalho configurável.
4. **Organizar** — análise, pré-visualização, movimentação confirmada e desfazer.
5. **Variantes** — tabela que cruza HTML/JS, PowerShell, `gh` e `vercel`, com execuções combinadas.

**HTML:** abre `gestmypc.html`, escolhe os comandos com as caixas, usa
`Copiar selecionados` ou `Descarregar .ps1`. O gerador de organização produz um script autónomo com
pré-visualização e `-Desfazer`.

**PowerShell:**

```powershell
powershell -ExecutionPolicy Bypass -File .\script\GestMyPC.ps1
powershell -ExecutionPolicy Bypass -File .\script\GestMyPC.ps1 -Modulo pc -Acao discos
powershell -ExecutionPolicy Bypass -File .\script\GestMyPC.ps1 -Modulo gh -Acao repos
powershell -ExecutionPolicy Bypass -File .\script\GestMyPC.ps1 -Modulo vercel -Acao projetos
```

## Módulos e ações

| Módulo | Ações |
| --- | --- |
| `pc` | `resumo`, `discos`, `processos`, `rede`, `arranque`, `servicos`, `atualizacoes`, `drivers`, `portas`, `limpeza`, `dns` |
| `gh` | `auth`, `estado`, `repos`, `prs`, `issues`, `releases`, `workflows`, `gists`, `utilizador`, `versoes` |
| `vercel` | `quem`, `equipas`, `projetos`, `deploys`, `env`, `dominios`, `ligar`, `pull`, `versoes` |
| `organizar` | `plano`, `executar`, `desfazer` |

Exemplos:

```powershell
.\GestMyPC.ps1 -Modulo organizar -Pastas Desktop,Downloads -Acao plano
.\GestMyPC.ps1 -Modulo organizar -Pastas Desktop,Downloads -Acao executar
.\GestMyPC.ps1 -Modulo organizar -Acao desfazer
```

## Cruzamento das variantes

| Objetivo | HTML / JS | PowerShell | GitHub CLI | Vercel CLI |
| --- | --- | --- | --- | --- |
| Versões | `navigator.userAgent` | `$PSVersionTable` | `gh --version` | `vercel --version` |
| Autenticar | — | — | `gh auth login` | `vercel login` |
| Identidade | — | `whoami` | `gh api user` | `vercel whoami` |
| Listar | — | `Get-ChildItem` | `gh repo list` | `vercel projects ls` |
| Publicar | — | — | `gh repo create --push` | `vercel deploy --prod` |
| Estado | `navigator.onLine` | `Get-Service` | `gh status` | `vercel ls` |
| Logs | — | `Get-WinEvent` | `gh run view --log` | `vercel logs` |
| Segredos / env | — | `$env:NOME` | `gh secret list` | `vercel env ls` |
| Limpeza | — | `-Modulo pc -Acao limpeza` | — | — |
| Organizar | gera `.ps1` | `-Modulo organizar` | — | — |

O EXE segue exatamente esta tabela nos separadores. Nada arranca como administrador; quando um
comando precisa de elevação ou de resposta interativa, abre um `cmd` e pede-te para decidir.

## Organizar: o que faz e o que não faz

- Move apenas **ficheiros soltos** na superfície de cada pasta base (Desktop, Downloads, Documentos,
  Imagens). Não entra em subpastas.
- Ignora `desktop.ini`, `Thumbs.db`, ficheiros ocultos/de sistema e nomes começados por `.`.
- Agrupa em `<base>\<destino>\<Categoria>` — por omissão `Organizado\Imagens`, `Organizado\Documentos`, etc.
- Em colisão de nome, acrescenta `-AAAAMMDD-HHMMSS-fff`.
- **Nunca apaga nada.** Cada movimento fica em `%LOCALAPPDATA%\GestMyPC\organizar-*.tsv`.
- `Desfazer` repõe a última organização (só quando o destino ainda existe e a origem está livre).
  O log é renomeado para `.desfeito`.

O separador **Organizar** do EXE mostra a lista antes de mover e pede confirmação. O HTML gera o
script equivalente, com `-Executar` e `-Desfazer`.

## Modos de linha de comandos do EXE

Úteis para automação e para testes; não abrem janela quando recebem um caminho de saída.

```powershell
.\gestmypc.exe /relatorio C:\temp\relatorio.txt
.\gestmypc.exe /plano C:\temp\teste C:\temp\plano.txt
.\gestmypc.exe /organizar C:\temp\teste C:\temp\resultado.txt
.\gestmypc.exe /desfazer C:\temp\desfazer.txt
```

`/plano` e `/organizar` usam a pasta indicada como base e todas as categorias (incluindo `Outros`).
`/organizar` move mesmo — usa apenas em pastas de teste ou quando é isso que queres.

## Compilar

```powershell
powershell -ExecutionPolicy Bypass -File .\fonte\build.ps1
```

Gera `gestmypc.exe` na raiz (~58 KB, `winexe`, sem dependências externas, apenas .NET Framework 4.x
incluído no Windows). Não precisa de Visual Studio, .NET SDK nem internet.

## Segurança

- O EXE é `asInvoker`: não pede administrador ao arrancar.
- O organização só atua dentro das pastas escolhidas; não toca no registo, drivers, `System32`,
  documentos dentro de subpastas nem na Reciclagem.
- Os campos livres só aceitam comandos começados por `gh` ou `vercel`.
- Comandos destrutivos (`vercel deploy --prod`, `vercel logout`) pedem confirmação no EXE.
- Comandos interativos (`gh auth login`, `gh repo create`) devem ser corridos no terminal que o EXE
  abre; a janela de saída não substitui um TTY.
- O HTML não tem credenciais, não chama APIs e não executa nada.

## Resolução de problemas

- **`gh` ou `vercel` não encontrado:** confirma `where gh` e `where vercel`. O EXE também procura em
  `C:\Program Files\GitHub CLI\` e `%APPDATA%\npm\`. O separador mostra o caminho detetado.
- **`vercel ls` falha:** a pasta indicada não está ligada. Corre `vercel link` nela (botão `Ligar pasta`)
  ou escolhe a pasta do projeto com `.vercel\`.
- **Acentos estranhos no terminal:** é a code page da consola; os ficheiros e a janela do EXE estão em
  UTF-8. Usa `chcp 65001` se precisares.
- **Script bloqueado:** `Unblock-File .\gestmypc-organizar.ps1` antes de correr.
- **Desfazer não repõe tudo:** se já existir um ficheiro com o nome original, o movimento é ignorado
  para não sobrescrever. Resolve à mão e volta a correr.

## Relação com o resto da pasta

Este projeto vive em `Filipe Pereira\pc`. A limpeza de temporários é do projeto irmão
`..\apps\limpadordepc` (LimpadorPC.exe); o Gest My PC mede, mas não apaga. A organização de pastas
deste repositório de projetos está descrita no `..\ORGANIZACAO.md`.
