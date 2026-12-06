<#
.SYNOPSIS
    Gest My PC — motor de linha de comandos (PC, GitHub CLI, Vercel CLI e organização).

.DESCRIPTION
    Faz o mesmo que o gestmypc.exe, mas em PowerShell 5.1+:
      * lê o PC (sistema, discos, processos, rede, arranque, serviços, updates, drivers, portas);
      * executa os comandos principais do gh e do vercel;
      * organiza ficheiros soltos por tipo, com pré-visualização, registo e desfazer.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\GestMyPC.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\GestMyPC.ps1 -Modulo pc -Acao discos

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\GestMyPC.ps1 -Modulo gh -Acao repos

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\GestMyPC.ps1 -Modulo vercel -Acao projetos

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\GestMyPC.ps1 -Modulo organizar -Pastas Desktop,Downloads -Acao plano

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\GestMyPC.ps1 -Modulo organizar -Acao executar

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\GestMyPC.ps1 -Modulo organizar -Acao desfazer
#>

[CmdletBinding()]
param(
    [ValidateSet('pc', 'gh', 'vercel', 'organizar')]
    [string] $Modulo,

    [ValidateSet(
        'resumo', 'discos', 'processos', 'rede', 'arranque', 'servicos', 'atualizacoes',
        'drivers', 'portas', 'limpeza', 'dns',
        'versoes', 'estado', 'auth', 'repos', 'prs', 'issues', 'releases', 'workflows', 'gists', 'utilizador',
        'quem', 'equipas', 'projetos', 'deploys', 'env', 'dominios', 'ligar', 'pull',
        'plano', 'executar', 'desfazer'
    )]
    [string] $Acao,

    [string[]] $Pastas = @('Desktop', 'Downloads'),
    [string] $Destino = 'Organizado',
    [switch] $IncluirOutros,
    [switch] $Executar
)

$ErrorActionPreference = 'Continue'

function Escrever-Titulo {
    param([string] $Texto, [ConsoleColor] $Cor = [ConsoleColor]::Cyan)
    Write-Host ''
    Write-Host ('= ' + $Texto + ' ' + ('=' * [Math]::Max(0, 60 - $Texto.Length))) -ForegroundColor $Cor
}

function Testar-Ferramenta {
    param([string] $Nome, [string] $Sugestao)
    $cmd = Get-Command $Nome -ErrorAction SilentlyContinue
    if (-not $cmd) {
        Write-Host ("Nao encontrado: {0}. {1}" -f $Nome, $Sugestao) -ForegroundColor Red
        return $false
    }
    Write-Host ("{0}: {1}" -f $Nome, $cmd.Source) -ForegroundColor DarkGray
    return $true
}

# ---------------------------------------------------------------------------
#  PC
# ---------------------------------------------------------------------------
function Mostrar-ResumoPc {
    $os = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue
    $cs = Get-CimInstance Win32_ComputerSystem -ErrorAction SilentlyContinue
    $cpu = Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1
    [pscustomobject]@{
        Computador   = $env:COMPUTERNAME
        Utilizador   = "$env:USERDOMAIN\$env:USERNAME"
        Sistema      = if ($os) { $os.Caption + ' ' + $os.Version } else { [Environment]::OSVersion.VersionString }
        CPU          = if ($cpu) { $cpu.Name } else { $env:PROCESSOR_IDENTIFIER }
        Nucleos      = if ($cpu) { $cpu.NumberOfCores } else { [Environment]::ProcessorCount }
        Threads      = if ($cpu) { $cpu.NumberOfLogicalProcessors } else { [Environment]::ProcessorCount }
        RAM_GB       = if ($cs) { [math]::Round($cs.TotalPhysicalMemory / 1GB, 1) } else { 0 }
        Livre_GB     = if ($os) { [math]::Round($os.FreePhysicalMemory / 1MB, 1) } else { 0 }
        Ligado_desde = if ($os) { $os.LastBootUpTime } else { $null }
        Uptime       = if ($os) { (Get-Date) - $os.LastBootUpTime } else { $null }
    } | Format-List
}

function Mostrar-Discos {
    Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3' -ErrorAction SilentlyContinue |
        Select-Object DeviceID, VolumeName,
            @{n = 'Total_GB'; e = { [math]::Round($_.Size / 1GB, 1) } },
            @{n = 'Livre_GB'; e = { [math]::Round($_.FreeSpace / 1GB, 1) } },
            @{n = 'Livre_pct'; e = { if ($_.Size) { [math]::Round($_.FreeSpace / $_.Size * 100, 0) } } } |
        Format-Table -AutoSize
}

function Mostrar-Processos {
    Get-Process | Sort-Object WS -Descending | Select-Object -First 15 Name, Id,
        @{n = 'RAM_MB'; e = { [math]::Round($_.WS / 1MB, 0) } }, CPU |
        Format-Table -AutoSize
}

function Mostrar-Rede {
    Get-NetIPConfiguration -ErrorAction SilentlyContinue |
        Where-Object { $_.IPv4DefaultGateway } |
        Select-Object InterfaceAlias,
            @{n = 'IPv4'; e = { $_.IPv4Address.IPAddress } },
            @{n = 'Gateway'; e = { $_.IPv4DefaultGateway.NextHop } },
            @{n = 'DNS'; e = { $_.DNSServer.ServerAddresses -join ', ' } } |
        Format-Table -AutoSize
}

function Mostrar-Arranque {
    Get-CimInstance Win32_StartupCommand -ErrorAction SilentlyContinue |
        Select-Object Name, Command, Location, User |
        Format-Table -AutoSize -Wrap
}

function Mostrar-Servicos {
    Get-Service | Where-Object Status -eq 'Running' | Sort-Object DisplayName |
        Select-Object -First 40 Status, Name, DisplayName |
        Format-Table -AutoSize
}

function Mostrar-Atualizacoes {
    Get-HotFix -ErrorAction SilentlyContinue | Sort-Object InstalledOn -Descending |
        Select-Object -First 12 HotFixID, Description, InstalledOn |
        Format-Table -AutoSize
}

function Mostrar-Drivers {
    Get-CimInstance Win32_PnPEntity -ErrorAction SilentlyContinue |
        Where-Object { $_.ConfigManagerErrorCode -ne 0 } |
        Select-Object Name, Status, ConfigManagerErrorCode, DeviceID |
        Format-Table -AutoSize -Wrap
}

function Mostrar-Portas {
    Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Sort-Object LocalPort |
        Select-Object LocalAddress, LocalPort, OwningProcess,
            @{n = 'Processo'; e = { (Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName } } |
        Format-Table -AutoSize
}

function Mostrar-Limpeza {
    $alvos = @($env:TEMP, (Join-Path $env:LOCALAPPDATA 'Temp'))
    foreach ($alvo in $alvos) {
        if (-not (Test-Path -LiteralPath $alvo)) { continue }
        $itens = @(Get-ChildItem -LiteralPath $alvo -Force -Recurse -ErrorAction SilentlyContinue)
        $mb = [math]::Round((($itens | Measure-Object Length -Sum).Sum) / 1MB, 1)
        Write-Host ('{0} -> {1} itens, {2} MB' -f $alvo, $itens.Count, $mb)
    }
    Write-Host 'Nada foi apagado. Para limpar a sério, usa o LimpadorPC.exe (projeto ..\limpadordepc).' -ForegroundColor Yellow
}

function Mostrar-Dns {
    Clear-DnsClientCache -ErrorAction SilentlyContinue
    ipconfig /flushdns | Out-String | Write-Host
}

function Invocar-Pc {
    switch ($Acao) {
        'discos'       { Escrever-Titulo 'Discos'; Mostrar-Discos }
        'processos'    { Escrever-Titulo 'Processos (top 15 por RAM)'; Mostrar-Processos }
        'rede'         { Escrever-Titulo 'Rede e DNS'; Mostrar-Rede }
        'arranque'     { Escrever-Titulo 'Programas de arranque'; Mostrar-Arranque }
        'servicos'     { Escrever-Titulo 'Serviços em execução'; Mostrar-Servicos }
        'atualizacoes' { Escrever-Titulo 'Atualizações instaladas'; Mostrar-Atualizacoes }
        'drivers'      { Escrever-Titulo 'Drivers com problema'; Mostrar-Drivers }
        'portas'       { Escrever-Titulo 'Portas à escuta'; Mostrar-Portas }
        'limpeza'      { Escrever-Titulo 'Temporários (só medir)'; Mostrar-Limpeza }
        'dns'          { Escrever-Titulo 'Limpar cache DNS'; Mostrar-Dns }
        default        { Escrever-Titulo 'Resumo do sistema'; Mostrar-ResumoPc }
    }
}

# ---------------------------------------------------------------------------
#  GitHub CLI
# ---------------------------------------------------------------------------
function Invocar-Gh {
    if (-not (Testar-Ferramenta 'gh' 'Instala com: winget install GitHub.cli')) { return }
    switch ($Acao) {
        'versoes'     { & gh --version }
        'estado'      { & gh status }
        'repos'       { & gh repo list --limit 20 }
        'prs'         { & gh pr list }
        'issues'      { & gh issue list }
        'releases'    { & gh release list }
        'workflows'   { & gh workflow list }
        'gists'       { & gh gist list }
        'utilizador'  { & gh api user --jq '.login' }
        default       { & gh auth status }
    }
}

# ---------------------------------------------------------------------------
#  Vercel CLI
# ---------------------------------------------------------------------------
function Invocar-Vercel {
    if (-not (Testar-Ferramenta 'vercel' 'Instala com: npm i -g vercel')) { return }
    switch ($Acao) {
        'versoes'   { & vercel --version }
        'equipas'   { & vercel teams ls }
        'projetos'  { & vercel projects ls }
        'deploys'   { & vercel ls }
        'env'       { & vercel env ls }
        'dominios'  { & vercel domains ls }
        'ligar'     { & vercel link }
        'pull'      { & vercel pull }
        default     { & vercel whoami }
    }
}

# ---------------------------------------------------------------------------
#  Organizar
# ---------------------------------------------------------------------------
function Obter-Mapa {
    $mapa = @{}
    $definicoes = @{
        'Imagens'      = '.jpg .jpeg .png .gif .bmp .webp .svg .heic .tif .tiff .ico .raw'
        'Documentos'   = '.pdf .doc .docx .xls .xlsx .ppt .pptx .txt .rtf .odt .ods .csv .md .epub .pages .numbers'
        'Vídeo'        = '.mp4 .mkv .avi .mov .wmv .webm .flv .m4v'
        'Áudio'        = '.mp3 .wav .flac .ogg .m4a .aac .wma'
        'Instaladores' = '.exe .msi .msix .appx .iso .img'
        'Arquivos'     = '.zip .rar .7z .tar .gz .bz2 .xz'
        'Código'       = '.js .ts .html .htm .css .json .py .cs .ps1 .bat .cmd .sh .sql .php .java .c .cpp .h .xml .yml .yaml'
        'Atalhos'      = '.lnk .url'
    }
    foreach ($categoria in $definicoes.Keys) {
        foreach ($ext in ($definicoes[$categoria] -split ' ')) {
            if ($ext.Trim().Length -gt 0) { $mapa[$ext.Trim().ToLowerInvariant()] = $categoria }
        }
    }
    return $mapa
}

function Obter-PastaBase {
    param([string] $Nome)
    switch ($Nome) {
        'Desktop'   { [Environment]::GetFolderPath('Desktop') }
        'Downloads' { Join-Path $env:USERPROFILE 'Downloads' }
        'Documents' { [Environment]::GetFolderPath('MyDocuments') }
        'Pictures'  { [Environment]::GetFolderPath('MyPictures') }
        default     { $Nome }
    }
}

function Obter-PastaRegistos {
    $pasta = Join-Path $env:LOCALAPPDATA 'GestMyPC'
    if (-not (Test-Path -LiteralPath $pasta)) { New-Item -ItemType Directory -Force -Path $pasta | Out-Null }
    return $pasta
}

function Construir-Plano {
    $mapa = Obter-Mapa
    $plano = New-Object System.Collections.ArrayList
    foreach ($nome in $Pastas) {
        $base = Obter-PastaBase $nome
        if (-not $base -or -not (Test-Path -LiteralPath $base)) {
            Write-Host ("Aviso: pasta inexistente: {0}" -f $nome) -ForegroundColor Yellow
            continue
        }
        Get-ChildItem -LiteralPath $base -File -Force -ErrorAction SilentlyContinue | ForEach-Object {
            if ($_.Name -in @('desktop.ini', 'Thumbs.db') -or $_.Name.StartsWith('.')) { return }
            $ext = $_.Extension.ToLowerInvariant()
            $cat = $mapa[$ext]
            if (-not $cat) {
                if (-not $IncluirOutros) { return }
                $cat = 'Outros'
            }
            [void] $plano.Add([pscustomobject]@{
                Origem    = $_.FullName
                Categoria = $cat
                Tamanho   = $_.Length
            })
        }
    }
    return @($plano)
}

function Mostrar-Plano {
    param($Plano)
    Write-Host ("Ficheiros: {0}   Destino: {1}" -f $Plano.Count, $Destino) -ForegroundColor Cyan
    if ($Plano.Count -eq 0) {
        Write-Host 'Nada para organizar com as opções atuais.' -ForegroundColor Yellow
        return
    }
    $Plano | Group-Object Categoria | Sort-Object Name | ForEach-Object {
        Write-Host ('  {0,-14} {1,4} ficheiro(s)' -f $_.Name, $_.Count)
    }
    Write-Host ''
    $Plano | Select-Object -First 40 | ForEach-Object {
        Write-Host ('  {0}  ->  {1}' -f (Split-Path -Leaf $_.Origem), $_.Categoria) -ForegroundColor DarkGray
    }
    if ($Plano.Count -gt 40) { Write-Host ('  … e mais {0}.' -f ($Plano.Count - 40)) -ForegroundColor DarkGray }
}

function Mover-Plano {
    param($Plano)
    $pastaLog = Obter-PastaRegistos
    $log = Join-Path $pastaLog ('organizar-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.tsv')
    $movidos = 0
    $falhas = 0
    foreach ($item in $Plano) {
        $base = Split-Path -Parent $item.Origem
        $pastaDestino = Join-Path (Join-Path $base $Destino) $item.Categoria
        if (-not (Test-Path -LiteralPath $pastaDestino)) { New-Item -ItemType Directory -Force -Path $pastaDestino | Out-Null }
        $alvo = Join-Path $pastaDestino (Split-Path -Leaf $item.Origem)
        if (Test-Path -LiteralPath $alvo) {
            $nome = [IO.Path]::GetFileNameWithoutExtension($item.Origem)
            $ext = [IO.Path]::GetExtension($item.Origem)
            $alvo = Join-Path $pastaDestino ($nome + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + $ext)
        }
        try {
            Move-Item -LiteralPath $item.Origem -Destination $alvo
            Add-Content -LiteralPath $log -Value ($item.Origem + [char]9 + $alvo) -Encoding UTF8
            $movidos++
        } catch {
            Write-Host ('  falhou: {0} ({1})' -f (Split-Path -Leaf $item.Origem), $_.Exception.Message) -ForegroundColor DarkYellow
            $falhas++
        }
    }
    Write-Host ('Movidos: {0}   Falhas: {1}' -f $movidos, $falhas) -ForegroundColor Green
    Write-Host ('Registo: {0}' -f $log) -ForegroundColor DarkGray
}

function Desfazer-Organizacao {
    $pastaLog = Join-Path $env:LOCALAPPDATA 'GestMyPC'
    $ultimo = Get-ChildItem -LiteralPath $pastaLog -Filter 'organizar-*.tsv' -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $ultimo) {
        Write-Host 'Nada para desfazer.' -ForegroundColor Yellow
        return
    }
    $linhas = @(Get-Content -LiteralPath $ultimo.FullName -Encoding UTF8)
    [array]::Reverse($linhas)
    $total = 0
    foreach ($linha in $linhas) {
        $partes = $linha -split [char]9, 2
        if ($partes.Count -ne 2) { continue }
        $origem = $partes[0]
        $atual = $partes[1]
        if ((Test-Path -LiteralPath $atual) -and -not (Test-Path -LiteralPath $origem)) {
            $pastaOrigem = Split-Path -Parent $origem
            if (-not (Test-Path -LiteralPath $pastaOrigem)) { New-Item -ItemType Directory -Force -Path $pastaOrigem | Out-Null }
            Move-Item -LiteralPath $atual -Destination $origem
            $total++
        }
    }
    Rename-Item -LiteralPath $ultimo.FullName -NewName ($ultimo.BaseName + '.desfeito')
    Write-Host ('Desfeitos {0} movimentos. Registo marcado como .desfeito.' -f $total) -ForegroundColor Green
}

function Invocar-Organizar {
    Escrever-Titulo 'Organizar pastas'
    switch ($Acao) {
        'desfazer' { Desfazer-Organizacao }
        'executar' {
            $plano = Construir-Plano
            Mostrar-Plano $plano
            if ($plano.Count -gt 0) { Mover-Plano $plano }
        }
        default {
            $plano = Construir-Plano
            Mostrar-Plano $plano
            if ($plano.Count -gt 0) {
                Write-Host ''
                Write-Host 'Pré-visualização apenas. Para mover:' -ForegroundColor Yellow
                Write-Host ('  powershell -ExecutionPolicy Bypass -File .\GestMyPC.ps1 -Modulo organizar -Acao executar -Pastas ' + ($Pastas -join ',')) -ForegroundColor DarkGray
            }
        }
    }
}

# ---------------------------------------------------------------------------
#  Menu / arranque
# ---------------------------------------------------------------------------
if (-not $Modulo) {
    Write-Host ''
    Write-Host '  Gest My PC' -ForegroundColor Green
    Write-Host '  PC · GitHub CLI · Vercel CLI · Organizar' -ForegroundColor DarkGray
    Write-Host ''
    Write-Host '   1  Resumo do PC'
    Write-Host '   2  Discos'
    Write-Host '   3  Processos (top 15)'
    Write-Host '   4  Rede e DNS'
    Write-Host '   5  GitHub — autenticação'
    Write-Host '   6  GitHub — repositórios'
    Write-Host '   7  Vercel — quem sou'
    Write-Host '   8  Vercel — projetos'
    Write-Host '   9  Organizar — pré-visualizar'
    Write-Host '  10  Organizar — executar'
    Write-Host '  11  Organizar — desfazer'
    Write-Host ''
    $escolha = Read-Host '  Escolhe (1-11)'
    switch ($escolha) {
        '1'  { $Modulo = 'pc'; $Acao = 'resumo' }
        '2'  { $Modulo = 'pc'; $Acao = 'discos' }
        '3'  { $Modulo = 'pc'; $Acao = 'processos' }
        '4'  { $Modulo = 'pc'; $Acao = 'rede' }
        '5'  { $Modulo = 'gh'; $Acao = 'auth' }
        '6'  { $Modulo = 'gh'; $Acao = 'repos' }
        '7'  { $Modulo = 'vercel'; $Acao = 'quem' }
        '8'  { $Modulo = 'vercel'; $Acao = 'projetos' }
        '9'  { $Modulo = 'organizar'; $Acao = 'plano' }
        '10' { $Modulo = 'organizar'; $Acao = 'executar' }
        '11' { $Modulo = 'organizar'; $Acao = 'desfazer' }
        default { Write-Host 'Opção inválida.' -ForegroundColor Red; return }
    }
}

if ($Executar -and $Modulo -eq 'organizar' -and $Acao -ne 'desfazer') { $Acao = 'executar' }

switch ($Modulo) {
    'pc'        { Invocar-Pc }
    'gh'        { Invocar-Gh }
    'vercel'    { Invocar-Vercel }
    'organizar' { Invocar-Organizar }
}

Write-Host ''
