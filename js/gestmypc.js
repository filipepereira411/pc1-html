'use strict';

/* =========================================================================
   Gest My PC — lógica da página
   O HTML lê o browser, gera comandos e nunca executa nada no sistema.
   Quem executa é o gestmypc.exe ou o script\GestMyPC.ps1.
   ========================================================================= */

const MAPA_EXTENSOES = {
  Imagens: ['.jpg', '.jpeg', '.png', '.gif', '.bmp', '.webp', '.svg', '.heic', '.tif', '.tiff', '.ico', '.raw'],
  Documentos: ['.pdf', '.doc', '.docx', '.xls', '.xlsx', '.ppt', '.pptx', '.txt', '.rtf', '.odt', '.ods', '.csv', '.md', '.epub', '.pages', '.numbers'],
  'Vídeo': ['.mp4', '.mkv', '.avi', '.mov', '.wmv', '.webm', '.flv', '.m4v'],
  'Áudio': ['.mp3', '.wav', '.flac', '.ogg', '.m4a', '.aac', '.wma'],
  Instaladores: ['.exe', '.msi', '.msix', '.appx', '.iso', '.img'],
  Arquivos: ['.zip', '.rar', '.7z', '.tar', '.gz', '.bz2', '.xz'],
  'Código': ['.js', '.ts', '.html', '.htm', '.css', '.json', '.py', '.cs', '.ps1', '.bat', '.cmd', '.sh', '.sql', '.php', '.java', '.c', '.cpp', '.h', '.xml', '.yml', '.yaml'],
  Atalhos: ['.lnk', '.url']
};

/* ----------------------------- comandos PC ------------------------------ */
const CMD_RESUMO = String.raw`$os  = Get-CimInstance Win32_OperatingSystem
$cs  = Get-CimInstance Win32_ComputerSystem
$cpu = Get-CimInstance Win32_Processor
[pscustomobject]@{
  Computador   = $env:COMPUTERNAME
  Utilizador   = $env:USERDOMAIN + '\' + $env:USERNAME
  Sistema      = $os.Caption + ' ' + $os.Version
  CPU          = $cpu.Name
  Nucleos      = $cpu.NumberOfCores
  Threads      = $cpu.NumberOfLogicalProcessors
  RAM_GB       = [math]::Round($cs.TotalPhysicalMemory / 1GB, 1)
  Livre_GB     = [math]::Round($os.FreePhysicalMemory / 1MB, 1)
  Ligado_desde = $os.LastBootUpTime
  Uptime       = (Get-Date) - $os.LastBootUpTime
} | Format-List`;

const CMD_DISCOS = String.raw`Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3' |
  Select-Object DeviceID, VolumeName,
    @{n='Total_GB';e={[math]::Round($_.Size/1GB,1)}},
    @{n='Livre_GB';e={[math]::Round($_.FreeSpace/1GB,1)}},
    @{n='Livre_pct';e={ if ($_.Size) { [math]::Round($_.FreeSpace/$_.Size*100,0) } }} |
  Format-Table -AutoSize`;

const CMD_PROCESSOS = String.raw`Get-Process | Sort-Object WS -Descending |
  Select-Object -First 15 Name, Id,
    @{n='RAM_MB';e={[math]::Round($_.WS/1MB,0)}}, CPU |
  Format-Table -AutoSize`;

const CMD_REDE = String.raw`Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } |
  Select-Object InterfaceAlias,
    @{n='IPv4';e={$_.IPv4Address.IPAddress}},
    @{n='Gateway';e={$_.IPv4DefaultGateway.NextHop}},
    @{n='DNS';e={$_.DNSServer.ServerAddresses -join ', '}} |
  Format-Table -AutoSize`;

const CMD_ARRANQUE = String.raw`Get-CimInstance Win32_StartupCommand |
  Select-Object Name, Command, Location, User |
  Format-Table -AutoSize -Wrap`;

const CMD_SERVICOS = String.raw`Get-Service | Where-Object Status -eq 'Running' |
  Sort-Object DisplayName | Select-Object -First 40 Status, Name, DisplayName |
  Format-Table -AutoSize`;

const CMD_ATUALIZACOES = String.raw`Get-HotFix | Sort-Object InstalledOn -Descending |
  Select-Object -First 12 HotFixID, Description, InstalledOn |
  Format-Table -AutoSize`;

const CMD_DRIVERS = String.raw`Get-CimInstance Win32_PnPEntity |
  Where-Object { $_.ConfigManagerErrorCode -ne 0 } |
  Select-Object Name, Status, ConfigManagerErrorCode, DeviceID |
  Format-Table -AutoSize -Wrap`;

const CMD_PORTAS = String.raw`Get-NetTCPConnection -State Listen | Sort-Object LocalPort |
  Select-Object LocalAddress, LocalPort, OwningProcess,
    @{n='Processo';e={(Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName}} |
  Format-Table -AutoSize`;

const CMD_LIMPEZA = String.raw`$alvos = @($env:TEMP, "$env:LOCALAPPDATA\Temp")
foreach ($alvo in $alvos) {
  if (-not (Test-Path -LiteralPath $alvo)) { continue }
  $itens = @(Get-ChildItem -LiteralPath $alvo -Force -Recurse -ErrorAction SilentlyContinue)
  $mb = [math]::Round((($itens | Measure-Object Length -Sum).Sum) / 1MB, 1)
  '{0} -> {1} itens, {2} MB' -f $alvo, $itens.Count, $mb
}
Write-Host 'Nada foi apagado. Apaga com o LimpadorPC.exe ou com o GestMyPC.ps1 -Modulo pc -Acao limpeza -Executar.' -ForegroundColor Yellow`;

const CMD_DNS = String.raw`Clear-DnsClientCache
ipconfig /flushdns`;

const ACOES_PC = [
  { id: 'pc-resumo', nome: 'Resumo do sistema', desc: 'SO, CPU, núcleos, RAM, utilizador e uptime.', cmd: CMD_RESUMO },
  { id: 'pc-discos', nome: 'Discos e espaço livre', desc: 'Unidades fixas, tamanho total e percentagem livre.', cmd: CMD_DISCOS },
  { id: 'pc-processos', nome: 'Top 15 processos por RAM', desc: 'Nome, PID, memória de trabalho e CPU acumulada.', cmd: CMD_PROCESSOS },
  { id: 'pc-rede', nome: 'Rede e DNS', desc: 'Interfaces ativas, IPv4, gateway e servidores DNS.', cmd: CMD_REDE },
  { id: 'pc-arranque', nome: 'Programas de arranque', desc: 'O que arranca com o Windows e onde está registado.', cmd: CMD_ARRANQUE },
  { id: 'pc-servicos', nome: 'Serviços em execução', desc: 'Primeiros 40 serviços ativos, por nome visível.', cmd: CMD_SERVICOS },
  { id: 'pc-atualizacoes', nome: 'Atualizações instaladas', desc: 'Últimos 12 hotfixes do Windows.', cmd: CMD_ATUALIZACOES },
  { id: 'pc-drivers', nome: 'Drivers com problema', desc: 'Dispositivos com ConfigManagerErrorCode diferente de 0.', cmd: CMD_DRIVERS },
  { id: 'pc-portas', nome: 'Portas à escuta', desc: 'Portas TCP em Listen e o processo dono de cada uma.', cmd: CMD_PORTAS },
  { id: 'pc-limpeza', nome: 'Medir temporários', desc: 'Conta e mede %TEMP% sem apagar nada.', cmd: CMD_LIMPEZA, perigo: 'só mede; não apaga' },
  { id: 'pc-dns', nome: 'Limpar cache DNS', desc: 'Útil quando um site teima em não resolver.', cmd: CMD_DNS }
];

/* ---------------------------- comandos gh ------------------------------ */
const ACOES_GH = [
  { id: 'gh-versao', nome: 'Versão do gh', desc: 'Confirma que o GitHub CLI está instalado e atualizado.', cmd: 'gh --version' },
  { id: 'gh-auth', nome: 'Estado da autenticação', desc: 'Conta, token, scopes e host configurado.', cmd: 'gh auth status' },
  { id: 'gh-status', nome: 'Resumo do teu trabalho', desc: 'PRs, issues e notificações atribuídas a ti.', cmd: 'gh status' },
  { id: 'gh-repos', nome: 'Repositórios', desc: 'Os primeiros 20 repositórios da conta.', cmd: 'gh repo list --limit 20' },
  { id: 'gh-prs', nome: 'Pull requests', desc: 'PRs abertos no repositório atual.', cmd: 'gh pr list' },
  { id: 'gh-pr-status', nome: 'Estado dos PRs', desc: 'PRs em que estás envolvido, com checks.', cmd: 'gh pr status' },
  { id: 'gh-issues', nome: 'Issues', desc: 'Issues abertas no repositório atual.', cmd: 'gh issue list' },
  { id: 'gh-releases', nome: 'Releases', desc: 'Releases publicadas no repositório atual.', cmd: 'gh release list' },
  { id: 'gh-workflows', nome: 'Workflows', desc: 'Ações de CI/CD definidas no repositório.', cmd: 'gh workflow list' },
  { id: 'gh-runs', nome: 'Últimas execuções', desc: '10 execuções de workflow mais recentes.', cmd: 'gh run list --limit 10' },
  { id: 'gh-gists', nome: 'Gists', desc: 'Os teus gists públicos e secretos.', cmd: 'gh gist list' },
  { id: 'gh-user', nome: 'Quem está autenticado', desc: 'Login da conta através da API GraphQL/REST.', cmd: 'gh api user --jq ".login"' },
  { id: 'gh-login', nome: 'Iniciar sessão', desc: 'Login interativo no browser ou com token.', cmd: 'gh auth login', perigo: 'interativo · precisa de terminal' },
  { id: 'gh-browse', nome: 'Abrir repositório no browser', desc: 'Abre a página do repo atual.', cmd: 'gh browse' }
];

/* --------------------------- comandos vercel ---------------------------- */
const ACOES_VERCEL = [
  { id: 'vercel-versao', nome: 'Versão do Vercel CLI', desc: 'Confirma a versão instalada.', cmd: 'vercel --version' },
  { id: 'vercel-quem', nome: 'Quem está autenticado', desc: 'Utilizador ou equipa da sessão atual.', cmd: 'vercel whoami' },
  { id: 'vercel-equipas', nome: 'Equipas', desc: 'Equipas a que a conta pertence.', cmd: 'vercel teams ls' },
  { id: 'vercel-projetos', nome: 'Projetos', desc: 'Projetos visíveis para a conta ou equipa.', cmd: 'vercel projects ls' },
  { id: 'vercel-deploys', nome: 'Deployments do projeto', desc: 'Precisa de uma pasta ligada com vercel link.', cmd: 'vercel ls' },
  { id: 'vercel-env', nome: 'Variáveis de ambiente', desc: 'Nomes e ambientes (development/preview/production).', cmd: 'vercel env ls' },
  { id: 'vercel-dominios', nome: 'Domínios', desc: 'Domínios registados na conta.', cmd: 'vercel domains ls' },
  { id: 'vercel-inspecionar', nome: 'Inspecionar deployment', desc: 'Detalhes de um deployment (substitui o URL).', cmd: 'vercel inspect <url>' },
  { id: 'vercel-logs', nome: 'Logs de um deployment', desc: 'Stream de logs (substitui o URL).', cmd: 'vercel logs <url>' },
  { id: 'vercel-link', nome: 'Ligar pasta ao projeto', desc: 'Cria/atualiza a pasta .vercel no projeto atual.', cmd: 'vercel link' },
  { id: 'vercel-pull', nome: 'Trazer ambiente do projeto', desc: 'Descarrega definições e .env.local do projeto ligado.', cmd: 'vercel pull' },
  { id: 'vercel-dev', nome: 'Servidor local', desc: 'Arranca o projeto em modo desenvolvimento.', cmd: 'vercel dev' },
  { id: 'vercel-deploy', nome: 'Publicar em produção', desc: 'Publica o diretório atual para produção.', cmd: 'vercel deploy --prod', perigo: 'publica em produção' },
  { id: 'vercel-logout', nome: 'Terminar sessão', desc: 'Remove as credenciais locais do CLI.', cmd: 'vercel logout', perigo: 'termina a sessão' }
];

/* ------------------------------ variantes ------------------------------- */
const VARIANTES = [
  { objetivo: 'Saber versões', html: 'navigator.userAgent + getHighEntropyValues()', ps: '$PSVersionTable', gh: 'gh --version', vercel: 'vercel --version' },
  { objetivo: 'Autenticar', html: '— (sem credenciais no browser)', ps: '—', gh: 'gh auth login', vercel: 'vercel login' },
  { objetivo: 'Ver identidade', html: '—', ps: 'whoami', gh: 'gh api user --jq .login', vercel: 'vercel whoami' },
  { objetivo: 'Listar repositórios / projetos', html: '—', ps: 'Get-ChildItem', gh: 'gh repo list --limit 20', vercel: 'vercel projects ls' },
  { objetivo: 'Publicar', html: '—', ps: '—', gh: 'gh repo create <nome> --private --source=. --push', vercel: 'vercel deploy --prod' },
  { objetivo: 'Ver estado', html: 'navigator.onLine', ps: 'Get-Service | Where-Object Status -eq Running', gh: 'gh status', vercel: 'vercel ls' },
  { objetivo: 'Ver logs', html: '—', ps: 'Get-WinEvent -LogName System -MaxEvents 20', gh: 'gh run view <id> --log', vercel: 'vercel logs <url>' },
  { objetivo: 'Segredos / variáveis', html: '—', ps: '$env:NOME', gh: 'gh secret list', vercel: 'vercel env ls' },
  { objetivo: 'Limpeza local', html: '—', ps: 'GestMyPC.ps1 -Modulo pc -Acao limpeza', gh: '—', vercel: '—' },
  { objetivo: 'Organizar uma pasta', html: 'gera o .ps1 com pré-visualização', ps: 'GestMyPC.ps1 -Modulo organizar', gh: '—', vercel: '—' },
  { objetivo: 'Abrir no browser', html: 'window.open(url)', ps: 'Start-Process <url>', gh: 'gh browse', vercel: 'vercel inspect <url> --open' }
];

const ACOES_VARIANTES = [
  { id: 'var-versoes', nome: 'Versões das três variantes', desc: 'PowerShell, gh e vercel numa só saída.', cmd: String.raw`$PSVersionTable.PSVersion
gh --version
vercel --version` },
  { id: 'var-identidade', nome: 'Identidade nas três variantes', desc: 'Quem és no Windows, no GitHub e na Vercel.', cmd: String.raw`whoami
gh api user --jq ".login"
vercel whoami` },
  { id: 'var-projetos', nome: 'Repositórios + projetos', desc: 'Lista lado a lado gh e vercel.', cmd: String.raw`gh repo list --limit 10
vercel projects ls` },
  { id: 'var-estado', nome: 'Estado global', desc: 'Trabalho no GitHub e deployments na Vercel.', cmd: String.raw`gh status
vercel ls` }
];

const TODOS_COMANDOS = [].concat(ACOES_PC, ACOES_GH, ACOES_VERCEL, ACOES_VARIANTES);

/* ------------------------------- utilidades ----------------------------- */
const $ = (seletor, raiz) => (raiz || document).querySelector(seletor);
const $$ = (seletor, raiz) => Array.from((raiz || document).querySelectorAll(seletor));

let avisoTimer = 0;
function avisar(mensagem, erro) {
  const caixa = $('#aviso');
  if (!caixa) return;
  caixa.textContent = mensagem;
  caixa.classList.toggle('erro', Boolean(erro));
  caixa.hidden = false;
  clearTimeout(avisoTimer);
  avisoTimer = setTimeout(() => { caixa.hidden = true; }, 3400);
}

async function copiar(texto) {
  try {
    await navigator.clipboard.writeText(texto);
    avisar('Copiado para a área de transferência.');
    return true;
  } catch (erro) {
    try {
      const area = document.createElement('textarea');
      area.value = texto;
      area.setAttribute('readonly', '');
      area.style.position = 'fixed';
      area.style.top = '-1000px';
      document.body.appendChild(area);
      area.select();
      const ok = document.execCommand('copy');
      area.remove();
      avisar(ok ? 'Copiado.' : 'Não foi possível copiar.', !ok);
      return ok;
    } catch (erro2) {
      avisar('O browser bloqueou a cópia. Seleciona o texto à mão.', true);
      return false;
    }
  }
}

function descarregar(nome, texto) {
  const conteudo = '\ufeff' + String(texto).replace(/\r?\n/g, '\r\n');
  const blob = new Blob([conteudo], { type: 'text/plain;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = nome;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1500);
  avisar('Descarregado: ' + nome);
}

function elemento(tag, classe, texto) {
  const el = document.createElement(tag);
  if (classe) el.className = classe;
  if (texto !== undefined && texto !== null) el.textContent = String(texto);
  return el;
}

/* -------------------------------- cartões ------------------------------- */
const CARTOES = [
  { id: 'sistema', rotulo: 'Sistema', cor: '#22c55e' },
  { id: 'nucleos', rotulo: 'Núcleos / threads', cor: '#22c55e' },
  { id: 'memoria', rotulo: 'Memória do dispositivo', cor: '#22c55e' },
  { id: 'ecra', rotulo: 'Ecrã', cor: '#60a5fa' },
  { id: 'ligacao', rotulo: 'Ligação', cor: '#22d3ee' },
  { id: 'bateria', rotulo: 'Bateria', cor: '#fbbf24' },
  { id: 'armazenamento', rotulo: 'Armazenamento do site', cor: '#a371f7' },
  { id: 'idioma', rotulo: 'Idioma / fuso', cor: '#93a4b5' },
  { id: 'janela', rotulo: 'Janela', cor: '#93a4b5' },
  { id: 'toque', rotulo: 'Toque', cor: '#93a4b5' },
  { id: 'gpu', rotulo: 'GPU (WebGL)', cor: '#a371f7', mono: true },
  { id: 'tempo', rotulo: 'Tempo nesta página', cor: '#22c55e' }
];

function desenharCartoes() {
  const alvo = $('#cartoesAmbiente');
  if (!alvo) return;
  CARTOES.forEach(cartao => {
    const artigo = elemento('article', 'cartao-ambiente' + (cartao.mono ? ' mono' : ''));
    artigo.style.setProperty('--cor', cartao.cor);
    artigo.appendChild(elemento('span', 'rotulo', cartao.rotulo));
    const valor = elemento('span', 'valor', '…');
    valor.id = 'amb-' + cartao.id;
    artigo.appendChild(valor);
    const nota = elemento('span', 'nota', '');
    nota.id = 'amb-nota-' + cartao.id;
    artigo.appendChild(nota);
    alvo.appendChild(artigo);
  });
}

function definirCartao(id, valor, nota) {
  const v = $('#amb-' + id);
  const n = $('#amb-nota-' + id);
  if (v) v.textContent = valor;
  if (n) n.textContent = nota || '';
}

function gpuWebGL() {
  try {
    const canvas = document.createElement('canvas');
    const gl = canvas.getContext('webgl') || canvas.getContext('experimental-webgl');
    if (!gl) return 'sem WebGL';
    const depuracao = gl.getExtension('WEBGL_debug_renderer_info');
    const renderer = depuracao ? gl.getParameter(depuracao.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER);
    return String(renderer || 'indisponível').replace(/\s+/g, ' ').trim();
  } catch (erro) {
    return 'indisponível';
  }
}

function bytesLegiveis(bytes) {
  if (!bytes && bytes !== 0) return '—';
  const unidades = ['B', 'KB', 'MB', 'GB', 'TB'];
  let n = Number(bytes);
  let i = 0;
  while (n >= 1024 && i < unidades.length - 1) { n /= 1024; i++; }
  return n.toFixed(n >= 10 || i === 0 ? 0 : 1).replace('.', ',') + ' ' + unidades[i];
}

async function lerAmbiente() {
  const ua = navigator.userAgent || '';
  const dados = navigator.userAgentData || null;
  let plataforma = dados && dados.platform ? dados.platform : (navigator.platform || '—');
  let arquitetura = '—';
  let versaoSo = '';

  if (dados && typeof dados.getHighEntropyValues === 'function') {
    try {
      const valores = await dados.getHighEntropyValues(['architecture', 'bitness', 'platformVersion', 'model']);
      if (valores.architecture) {
        arquitetura = valores.architecture + (valores.bitness ? ' · ' + valores.bitness + ' bits' : '');
      }
      if (valores.platformVersion) versaoSo = 'SO ' + valores.platformVersion;
    } catch (erro) { /* opcional */ }
  }

  definirCartao('sistema', plataforma + (arquitetura !== '—' ? ' · ' + arquitetura : ''), versaoSo || 'visto pelo browser');
  definirCartao('nucleos', (navigator.hardwareConcurrency || '—') + ' threads', 'hardwareConcurrency');
  definirCartao('memoria', navigator.deviceMemory ? navigator.deviceMemory + ' GB (aprox.)' : 'não exposta', 'deviceMemory · valor arredondado');
  definirCartao(
    'ecra',
    window.screen.width + ' × ' + window.screen.height + ' @ ' + (window.devicePixelRatio || 1) + 'x',
    (window.screen.colorDepth || '?') + ' bits · orientação ' + (window.screen.orientation ? window.screen.orientation.type : '—')
  );
  definirCartao('idioma', navigator.language || '—', Intl.DateTimeFormat().resolvedOptions().timeZone || '—');

  atualizarLigacao();
  await atualizarArmazenamento();
  await atualizarBateria();

  const gpu = gpuWebGL();
  definirCartao('gpu', gpu.length > 90 ? gpu.slice(0, 88) + '…' : gpu, 'renderer do WebGL');
  definirCartao('toque', (navigator.maxTouchPoints || 0) + ' pontos', navigator.maxTouchPoints ? 'ecrã tátil' : 'rato/teclado');
}

function atualizarLigacao() {
  const ligacao = navigator.connection || navigator.mozConnection || navigator.webkitConnection || null;
  const online = navigator.onLine;
  const detalhe = ligacao
    ? [ligacao.effectiveType, ligacao.downlink ? ligacao.downlink + ' Mb/s' : '', ligacao.rtt ? ligacao.rtt + ' ms' : ''].filter(Boolean).join(' · ')
    : 'sem Network Information API';
  definirCartao('ligacao', online ? 'Online' : 'Offline', detalhe);
  const chip = $('#chipRede');
  if (chip) {
    chip.textContent = online ? 'Rede: online' : 'Rede: offline';
    chip.className = 'chip ' + (online ? 'ok' : 'erro');
  }
}

async function atualizarArmazenamento() {
  if (navigator.storage && typeof navigator.storage.estimate === 'function') {
    try {
      const estimativa = await navigator.storage.estimate();
      definirCartao('armazenamento', bytesLegiveis(estimativa.usage), 'de ' + bytesLegiveis(estimativa.quota) + ' disponíveis para este site');
      return;
    } catch (erro) { /* opcional */ }
  }
  definirCartao('armazenamento', 'não exposto', 'Storage API indisponível');
}

async function atualizarBateria() {
  if (!navigator.getBattery) {
    definirCartao('bateria', 'não exposta', 'Battery API indisponível');
    return;
  }
  try {
    const bateria = await navigator.getBattery();
    const pintar = () => {
      const nivel = Math.round(bateria.level * 100);
      definirCartao(
        'bateria',
        nivel + '%',
        (!bateria.charging && bateria.dischargingTime !== Infinity && bateria.dischargingTime > 0)
          ? 'descarrega em ~' + Math.round(bateria.dischargingTime / 60) + ' min'
          : (bateria.charging ? 'a carregar' : (bateria.chargingTime === 0 ? 'carregada' : 'ligada à corrente'))
      );
    };
    pintar();
    bateria.addEventListener('levelchange', pintar);
    bateria.addEventListener('chargingchange', pintar);
  } catch (erro) {
    definirCartao('bateria', 'não exposta', 'permissão negada ou sem bateria');
  }
}

function atualizarRelogio() {
  const agora = new Date();
  const chip = $('#chipHora');
  if (chip) chip.textContent = agora.toLocaleTimeString('pt-PT');
  const pal = $('#chipPlataforma');
  if (pal && !pal.dataset.feito) {
    const dados = navigator.userAgentData || null;
    const nome = dados && dados.platform ? dados.platform : (navigator.platform || '—');
    pal.textContent = 'Plataforma: ' + nome;
    pal.dataset.feito = '1';
  }
  const ecra = $('#chipEcra');
  if (ecra && !ecra.dataset.feito) {
    ecra.textContent = 'Ecrã: ' + window.screen.width + '×' + window.screen.height;
    ecra.dataset.feito = '1';
  }
  const janela = $('#amb-janela');
  if (janela) definirCartao('janela', window.innerWidth + ' × ' + window.innerHeight, 'viewport interior');
  const tempo = $('#amb-tempo');
  if (tempo) {
    const segundos = Math.floor(performance.now() / 1000);
    const m = Math.floor(segundos / 60);
    const s = segundos % 60;
    definirCartao('tempo', m + ' min ' + String(s).padStart(2, '0') + ' s', 'desde que abriste a página');
  }
}

/* ---------------------------- cartões de comando ------------------------- */
function desenharComandos(lista, modulo, alvo) {
  const destino = typeof alvo === 'string' ? $(alvo) : alvo;
  if (!destino) return;
  lista.forEach(item => {
    const artigo = elemento('article', 'comando');
    artigo.dataset.id = item.id;
    if (item.perigo) artigo.dataset.perigo = 'true';

    const cabecalho = elemento('header');
    const rotulo = elemento('label', 'escolha');
    const caixa = elemento('input');
    caixa.type = 'checkbox';
    caixa.dataset.comando = item.id;
    caixa.dataset.modulo = modulo;
    caixa.setAttribute('aria-label', 'Selecionar: ' + item.nome);
    rotulo.appendChild(caixa);
    rotulo.appendChild(elemento('span', 'nome', item.nome));
    cabecalho.appendChild(rotulo);
    cabecalho.appendChild(elemento('span', 'etiqueta', modulo));

    const descricao = elemento('p', 'desc', item.desc);
    const pre = elemento('pre');
    pre.appendChild(elemento('code', '', item.cmd));

    const acoes = elemento('div', 'acoes');
    const botao = elemento('button', 'btn pequeno', 'Copiar');
    botao.type = 'button';
    botao.dataset.copiar = item.cmd;
    acoes.appendChild(botao);
    if (item.perigo) acoes.appendChild(elemento('span', 'aviso-linha', '⚠ ' + item.perigo));

    artigo.appendChild(cabecalho);
    artigo.appendChild(descricao);
    artigo.appendChild(pre);
    artigo.appendChild(acoes);
    destino.appendChild(artigo);
  });
}

function desenharTabelaVariantes() {
  const corpo = $('#tabelaVariantes');
  if (!corpo) return;
  VARIANTES.forEach(linha => {
    const tr = document.createElement('tr');
    const alvos = [
      { texto: linha.objetivo, forte: true },
      { texto: linha.html, codigo: true },
      { texto: linha.ps, codigo: true },
      { texto: linha.gh, codigo: true },
      { texto: linha.vercel, codigo: true }
    ];
    alvos.forEach(celula => {
      const td = document.createElement('td');
      if (celula.forte) {
        td.appendChild(elemento('strong', '', celula.texto));
      } else if (celula.codigo) {
        if (celula.texto === '—') td.textContent = '—';
        else td.appendChild(elemento('code', '', celula.texto));
      } else {
        td.textContent = celula.texto;
      }
      tr.appendChild(td);
    });
    corpo.appendChild(tr);
  });
  const contagem = $('#contagemVariantes');
  if (contagem) contagem.textContent = String(VARIANTES.length);
}

/* ------------------------------- seleção -------------------------------- */
function atualizarSelecao() {
  const marcados = $$('input[data-comando]:checked');
  const contador = $('#selecionados');
  if (contador) contador.textContent = String(marcados.length);
  try {
    localStorage.setItem('gestmypc-selecao', JSON.stringify(marcados.map(c => c.dataset.comando)));
  } catch (erro) { /* sem persistência */ }
}

function restaurarSelecao() {
  let guardados = [];
  try {
    guardados = JSON.parse(localStorage.getItem('gestmypc-selecao') || '[]');
  } catch (erro) { guardados = []; }
  if (!Array.isArray(guardados) || !guardados.length) return;
  $$('input[data-comando]').forEach(caixa => {
    if (guardados.indexOf(caixa.dataset.comando) !== -1) caixa.checked = true;
  });
}

function selecionarModulo(modulo) {
  $$('input[data-comando][data-modulo="' + modulo + '"]').forEach(c => { c.checked = true; });
  atualizarSelecao();
}

function limparModulo(modulo) {
  $$('input[data-comando][data-modulo="' + modulo + '"]').forEach(c => { c.checked = false; });
  atualizarSelecao();
}

function gerarScript() {
  const marcados = $$('input[data-comando]:checked');
  if (!marcados.length) {
    avisar('Seleciona pelo menos um comando.', true);
    return null;
  }
  const blocos = marcados.map(caixa => {
    const item = TODOS_COMANDOS.find(i => i.id === caixa.dataset.comando);
    if (!item) return '';
    return '# --- ' + item.nome + ' ---\r\n' + item.cmd;
  }).filter(Boolean);

  const cabecalho = [
    '# Gest My PC — comandos gerados em ' + new Date().toLocaleString('pt-PT'),
    '# Executar: powershell -ExecutionPolicy Bypass -File .\\gestmypc-comandos.ps1',
    '# Nada e executado automaticamente ao abrir o ficheiro.',
    '$ErrorActionPreference = "Continue"',
    ''
  ].join('\r\n');

  return cabecalho + '\r\n' + blocos.join('\r\n\r\n') + '\r\n';
}

/* ------------------------------ organizar ------------------------------- */
function valorDestino() {
  const bruto = ($('#pastaDestino') && $('#pastaDestino').value) || 'Organizado';
  const limpo = bruto.replace(/[<>:"/\\|?*']/g, '').replace(/\s+/g, ' ').trim();
  return limpo || 'Organizado';
}

function mapaParaPowerShell() {
  const linhas = [];
  Object.keys(MAPA_EXTENSOES).forEach(categoria => {
    MAPA_EXTENSOES[categoria].forEach(extensao => {
      linhas.push("  '" + extensao + "' = '" + categoria + "'");
    });
  });
  return linhas.join('\n');
}

function gerarScriptOrganizador() {
  const pastas = $$('input[name="pasta"]:checked').map(i => i.value);
  if (!pastas.length) { avisar('Escolhe pelo menos uma pasta base.', true); return null; }
  const categorias = $$('[data-categoria]:checked').map(i => i.dataset.categoria);
  if (!categorias.length) { avisar('Escolhe pelo menos uma categoria.', true); return null; }

  const destino = valorDestino();
  const incluirOutros = $('#incluirOutros').checked ? '$true' : '$false';
  const listaPastas = pastas.map(p => "'" + p + "'").join(', ');
  const listaCategorias = categorias.map(c => "'" + c + "'").join(', ');
  const mapa = mapaParaPowerShell();

  const texto = String.raw`# Gest My PC - organizar pastas
# Gerado em ` + new Date().toLocaleString('pt-PT') + String.raw`
#
# Pre-visualizar: powershell -ExecutionPolicy Bypass -File .\gestmypc-organizar.ps1
# Executar:       powershell -ExecutionPolicy Bypass -File .\gestmypc-organizar.ps1 -Executar
# Desfazer:       powershell -ExecutionPolicy Bypass -File .\gestmypc-organizar.ps1 -Desfazer
#
# So mexe em ficheiros na superficie de cada pasta. Nao apaga nada.
# Registo: %LOCALAPPDATA%\GestMyPC\organizar-AAAAMMDD-HHMMSS.tsv

[CmdletBinding()]
param(
  [switch]$Executar,
  [switch]$Desfazer
)

$ErrorActionPreference = 'Stop'
$pastas = @(` + listaPastas + String.raw`)
$categorias = @(` + listaCategorias + String.raw`)
$destinoNome = '` + destino + String.raw`'
$incluirOutros = ` + incluirOutros + String.raw`
$logDir = Join-Path $env:LOCALAPPDATA 'GestMyPC'

$mapa = @{
` + mapa + String.raw`
}

function Obter-PastaBase {
  param([string]$Nome)
  switch ($Nome) {
    'Desktop'   { [Environment]::GetFolderPath('Desktop') }
    'Downloads' { Join-Path $env:USERPROFILE 'Downloads' }
    'Documents' { [Environment]::GetFolderPath('MyDocuments') }
    'Pictures'  { [Environment]::GetFolderPath('MyPictures') }
  }
}

if ($Desfazer) {
  $ultimo = Get-ChildItem -LiteralPath $logDir -Filter 'organizar-*.tsv' -File -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
  if (-not $ultimo) { Write-Host 'Nada para desfazer.' -ForegroundColor Yellow; return }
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
  Write-Host ("Desfeitos {0} movimentos." -f $total) -ForegroundColor Green
  return
}

$plano = New-Object System.Collections.ArrayList
foreach ($nomePasta in $pastas) {
  $base = Obter-PastaBase $nomePasta
  if (-not $base -or -not (Test-Path -LiteralPath $base)) { continue }
  Get-ChildItem -LiteralPath $base -File -Force -ErrorAction SilentlyContinue | ForEach-Object {
    if ($_.Name -in @('desktop.ini', 'Thumbs.db') -or $_.Name.StartsWith('.')) { return }
    $ext = $_.Extension.ToLowerInvariant()
    $cat = $mapa[$ext]
    if (-not $cat) {
      if (-not $incluirOutros) { return }
      $cat = 'Outros'
    }
    if ($cat -ne 'Outros' -and $cat -notin $categorias) { return }
    [void]$plano.Add([pscustomobject]@{
      Origem    = $_.FullName
      Categoria = $cat
      Tamanho   = $_.Length
    })
  }
}

Write-Host ("Gest My PC - organizar: {0} ficheiro(s)" -f $plano.Count) -ForegroundColor Cyan
$plano | Group-Object Categoria | Sort-Object Name | ForEach-Object {
  Write-Host ("  {0,-14} {1,4} ficheiro(s)" -f $_.Name, $_.Count)
}
if ($plano.Count -eq 0) { return }

if (-not $Executar) {
  $plano | Select-Object -First 30 | ForEach-Object {
    Write-Host ("  {0}  ->  {1}" -f (Split-Path -Leaf $_.Origem), $_.Categoria) -ForegroundColor DarkGray
  }
  Write-Host 'Pre-visualizacao apenas. Repete com -Executar para mover.' -ForegroundColor Yellow
  return
}

New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$log = Join-Path $logDir ('organizar-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.tsv')
$movidos = 0
$falhas = 0
foreach ($item in $plano) {
  $pastaDestino = Join-Path (Join-Path (Split-Path -Parent $item.Origem) $destinoNome) $item.Categoria
  New-Item -ItemType Directory -Force -Path $pastaDestino | Out-Null
  $alvo = Join-Path $pastaDestino (Split-Path -Leaf $item.Origem)
  if (Test-Path -LiteralPath $alvo) {
    $nome = [IO.Path]::GetFileNameWithoutExtension($item.Origem)
    $ext = [IO.Path]::GetExtension($item.Origem)
    $alvo = Join-Path $pastaDestino ($nome + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + $ext)
  }
  try {
    Move-Item -LiteralPath $item.Origem -Destination $alvo
    Add-Content -LiteralPath $log -Value ($item.Origem + [char]9 + $alvo) -Encoding UTF8
    $movidos++
  } catch {
    $falhas++
  }
}
Write-Host ("Movidos {0}; falhas {1}. Registo: {2}" -f $movidos, $falhas, $log) -ForegroundColor Green
`;

  return texto;
}

function desenharMapaExtensoes() {
  const corpo = $('#mapaExtensoes');
  if (!corpo) return;
  corpo.textContent = '';
  const destino = valorDestino();
  Object.keys(MAPA_EXTENSOES).forEach(categoria => {
    const tr = document.createElement('tr');
    const tdCat = document.createElement('td');
    tdCat.appendChild(elemento('strong', '', categoria));
    const tdExt = document.createElement('td');
    tdExt.appendChild(elemento('code', '', MAPA_EXTENSOES[categoria].join(' ')));
    const tdDestino = document.createElement('td');
    tdDestino.appendChild(elemento('code', '', destino + '\\' + categoria));
    tr.appendChild(tdCat);
    tr.appendChild(tdExt);
    tr.appendChild(tdDestino);
    corpo.appendChild(tr);
  });
}

/* -------------------------------- tabs ---------------------------------- */
function mostrarPainel(chave, focar) {
  const separadores = $$('.separadores button[data-painel]');
  separadores.forEach(botao => {
    const ativo = botao.dataset.painel === chave;
    botao.setAttribute('aria-selected', ativo ? 'true' : 'false');
    botao.tabIndex = ativo ? 0 : -1;
    if (ativo && focar) botao.focus();
  });
  $$('main > section.painel').forEach(secao => {
    secao.hidden = secao.id !== 'painel-' + chave;
  });
  if (window.location.hash !== '#' + chave) {
    try { history.replaceState(null, '', '#' + chave); } catch (erro) { /* file:// */ }
  }
  window.scrollTo({ top: 0, behavior: 'smooth' });
}

function ligarSeparadores() {
  const separadores = $$('.separadores button[data-painel]');
  separadores.forEach(botao => {
    botao.addEventListener('click', () => mostrarPainel(botao.dataset.painel));
    botao.addEventListener('keydown', evento => {
      const indice = separadores.indexOf(botao);
      let novo = -1;
      if (evento.key === 'ArrowRight') novo = (indice + 1) % separadores.length;
      else if (evento.key === 'ArrowLeft') novo = (indice - 1 + separadores.length) % separadores.length;
      else if (evento.key === 'Home') novo = 0;
      else if (evento.key === 'End') novo = separadores.length - 1;
      if (novo !== -1) {
        evento.preventDefault();
        mostrarPainel(separadores[novo].dataset.painel, true);
      }
    });
  });

  const inicial = (window.location.hash || '#pc').replace('#', '');
  const valida = separadores.some(b => b.dataset.painel === inicial) ? inicial : 'pc';
  mostrarPainel(valida, false);
}

/* -------------------------------- eventos -------------------------------- */
function ligarEventos() {
  document.addEventListener('click', evento => {
    const alvo = evento.target;

    const copiarBtn = alvo.closest('button[data-copiar]');
    if (copiarBtn) {
      copiar(copiarBtn.dataset.copiar || '');
      return;
    }

    const selecionar = alvo.closest('[data-selecionar-modulo]');
    if (selecionar) {
      selecionarModulo(selecionar.dataset.selecionarModulo);
      return;
    }

    const limpar = alvo.closest('[data-limpar-modulo]');
    if (limpar) {
      limparModulo(limpar.dataset.limparModulo);
      return;
    }
  });

  document.addEventListener('change', evento => {
    if (evento.target.matches('input[data-comando]')) atualizarSelecao();
  });

  const copiarSelecionados = $('#copiarSelecionados');
  if (copiarSelecionados) {
    copiarSelecionados.addEventListener('click', () => {
      const texto = gerarScript();
      if (texto) copiar(texto);
    });
  }

  const descarregarSelecionados = $('#descarregarSelecionados');
  if (descarregarSelecionados) {
    descarregarSelecionados.addEventListener('click', () => {
      const texto = gerarScript();
      if (texto) descarregar('gestmypc-comandos.ps1', texto);
    });
  }

  const limparSelecionados = $('#limparSelecionados');
  if (limparSelecionados) {
    limparSelecionados.addEventListener('click', () => {
      $$('input[data-comando]').forEach(c => { c.checked = false; });
      atualizarSelecao();
    });
  }

  const ghCopiar = $('#ghCopiar');
  if (ghCopiar) {
    ghCopiar.addEventListener('click', () => {
      const valor = ($('#ghLivre').value || '').trim();
      if (!valor) { avisar('Escreve os argumentos depois de gh.', true); return; }
      copiar('gh ' + valor);
    });
  }

  const vercelCopiar = $('#vercelCopiar');
  if (vercelCopiar) {
    vercelCopiar.addEventListener('click', () => {
      const valor = ($('#vercelLivre').value || '').trim();
      if (!valor) { avisar('Escreve os argumentos depois de vercel.', true); return; }
      copiar('vercel ' + valor);
    });
  }

  const organizarScript = $('#organizarScript');
  if (organizarScript) {
    organizarScript.addEventListener('click', () => {
      const texto = gerarScriptOrganizador();
      if (texto) descarregar('gestmypc-organizar.ps1', texto);
    });
  }

  const organizarCopiar = $('#organizarCopiar');
  if (organizarCopiar) {
    organizarCopiar.addEventListener('click', () => {
      const texto = gerarScriptOrganizador();
      if (texto) copiar(texto);
    });
  }

  const organizarPreview = $('#organizarPreview');
  if (organizarPreview) {
    organizarPreview.addEventListener('click', () => {
      const texto = gerarScriptOrganizador();
      if (!texto) return;
      const pre = $('#organizarPlano');
      pre.textContent = texto;
      pre.hidden = false;
      pre.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
      avisar('Script gerado. O plano real aparece ao correr no PowerShell.');
    });
  }

  const destino = $('#pastaDestino');
  if (destino) destino.addEventListener('input', desenharMapaExtensoes);

  const incluirOutros = $('#incluirOutros');
  if (incluirOutros) incluirOutros.addEventListener('change', desenharMapaExtensoes);

  window.addEventListener('online', atualizarLigacao);
  window.addEventListener('offline', atualizarLigacao);
  if (navigator.connection) {
    try { navigator.connection.addEventListener('change', atualizarLigacao); } catch (erro) { /* opcional */ }
  }
  window.addEventListener('resize', atualizarRelogio);
}

function caminhoLocal() {
  if (location.protocol !== 'file:') {
    return location.origin + location.pathname;
  }
  let caminho = decodeURIComponent(location.pathname);
  caminho = caminho.replace(/^\/([A-Za-z]:)/, '$1').replace(/\//g, '\\');
  return caminho;
}

function escreverRodape() {
  const rodape = $('#rodapeCaminho');
  if (!rodape) return;
  const caminho = caminhoLocal();
  if (location.protocol === 'file:') {
    const exe = caminho.replace(/gestmypc\.html$/i, 'gestmypc.exe');
    rodape.textContent = 'EXE: ' + exe;
    rodape.title = 'Duplo clique no gestmypc.exe para executar estes comandos.';
  } else {
    rodape.textContent = 'HTML servido em ' + caminho + ' · o EXE corre em local.';
  }
}

/* -------------------------------- arranque -------------------------------- */
function iniciar() {
  desenharCartoes();
  desenharComandos(ACOES_PC, 'pc', '#acoesPc');
  desenharComandos(ACOES_GH, 'gh', '#acoesGh');
  desenharComandos(ACOES_VERCEL, 'vercel', '#acoesVercel');
  desenharComandos(ACOES_VARIANTES, 'variantes', '#acoesVariantes');
  desenharTabelaVariantes();
  desenharMapaExtensoes();
  ligarSeparadores();
  ligarEventos();
  restaurarSelecao();
  atualizarSelecao();

  const totalPc = $('#pcTotal');
  if (totalPc) totalPc.textContent = ACOES_PC.length + ' comandos';

  lerAmbiente();
  atualizarRelogio();
  setInterval(atualizarRelogio, 1000);
  escreverRodape();

  const versao = $('#amb-sistema');
  if (versao) versao.title = navigator.userAgent;
}

if (document.readyState === 'loading') {
  document.addEventListener('DOMContentLoaded', iniciar);
} else {
  iniciar();
}
