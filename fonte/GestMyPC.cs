using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GestMyPC
{
    internal static class Cores
    {
        public static readonly Color Fundo = Color.FromArgb(11, 16, 21);
        public static readonly Color Painel = Color.FromArgb(21, 28, 36);
        public static readonly Color Painel2 = Color.FromArgb(26, 35, 48);
        public static readonly Color Painel3 = Color.FromArgb(32, 43, 58);
        public static readonly Color Borda = Color.FromArgb(36, 48, 64);
        public static readonly Color BordaForte = Color.FromArgb(51, 68, 90);
        public static readonly Color Texto = Color.FromArgb(230, 237, 243);
        public static readonly Color Suave = Color.FromArgb(147, 164, 181);
        public static readonly Color Fraco = Color.FromArgb(107, 125, 144);
        public static readonly Color Verde = Color.FromArgb(34, 197, 94);
        public static readonly Color Roxo = Color.FromArgb(163, 113, 247);
        public static readonly Color Azul = Color.FromArgb(96, 165, 250);
        public static readonly Color Amarelo = Color.FromArgb(251, 191, 36);
        public static readonly Color Vermelho = Color.FromArgb(248, 113, 113);
    }

    internal sealed class Disco
    {
        public string Unidade;
        public string Tipo;
        public double TotalGb;
        public double LivreGb;
        public int PercentagemLivre;
    }

    internal sealed class ProcessoInfo
    {
        public string Nome;
        public int Pid;
        public double RamMb;
    }

    internal static class Info
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MemoriaEstado
        {
            public uint Tamanho;
            public uint Carga;
            public ulong TotalFisica;
            public ulong DisponivelFisica;
            public ulong TotalPagina;
            public ulong DisponivelPagina;
            public ulong TotalVirtual;
            public ulong DisponivelVirtual;
            public ulong DisponivelExtendida;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MemoriaEstado estado);

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

        private static string Registo(string chave, string valor)
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(chave))
                {
                    if (k == null) return "";
                    object v = k.GetValue(valor);
                    return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
                }
            }
            catch { return ""; }
        }

        public static string NomeMaquina()
        {
            return Environment.MachineName;
        }

        public static string Utilizador()
        {
            return Environment.UserDomainName + "\\" + Environment.UserName;
        }

        public static string Sistema()
        {
            string produto = Registo(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName");
            string versao = Registo(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion");
            string build = Registo(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild");
            if (string.IsNullOrEmpty(produto)) produto = Environment.OSVersion.VersionString;
            if (!string.IsNullOrEmpty(versao)) produto += " " + versao;
            if (!string.IsNullOrEmpty(build)) produto += " (build " + build + ")";
            return produto;
        }

        public static string Cpu()
        {
            string nome = Registo(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
            if (string.IsNullOrEmpty(nome)) nome = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "CPU desconhecida";
            return nome.Trim();
        }

        public static int Nucleos()
        {
            return Environment.ProcessorCount;
        }

        public static void Ram(out double totalGb, out double livreGb)
        {
            totalGb = 0;
            livreGb = 0;
            try
            {
                MemoriaEstado estado = new MemoriaEstado();
                estado.Tamanho = (uint)Marshal.SizeOf(typeof(MemoriaEstado));
                if (GlobalMemoryStatusEx(ref estado))
                {
                    totalGb = estado.TotalFisica / 1073741824.0;
                    livreGb = estado.DisponivelFisica / 1073741824.0;
                }
            }
            catch { }
        }

        public static string Uptime()
        {
            try
            {
                TimeSpan t = TimeSpan.FromMilliseconds(GetTickCount64());
                return string.Format(CultureInfo.InvariantCulture, "{0}d {1}h {2}m", (int)t.TotalDays, t.Hours, t.Minutes);
            }
            catch { return "—"; }
        }

        public static string IpPrincipal()
        {
            string primeiro = "";
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (string.IsNullOrEmpty(primeiro)) primeiro = ip;
                        return ip;
                    }
                }
            }
            catch { }
            return string.IsNullOrEmpty(primeiro) ? "sem IPv4" : primeiro;
        }

        public static List<Disco> Discos()
        {
            List<Disco> lista = new List<Disco>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (!d.IsReady) continue;
                        if (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable) continue;
                        double total = d.TotalSize / 1073741824.0;
                        double livre = d.AvailableFreeSpace / 1073741824.0;
                        Disco disco = new Disco();
                        disco.Unidade = d.Name.TrimEnd('\\');
                        disco.Tipo = d.DriveType == DriveType.Removable ? "Removível" : "Fixo";
                        disco.TotalGb = total;
                        disco.LivreGb = livre;
                        disco.PercentagemLivre = total > 0 ? (int)Math.Round(livre / total * 100.0) : 0;
                        lista.Add(disco);
                    }
                    catch { }
                }
            }
            catch { }
            return lista;
        }

        public static List<ProcessoInfo> Processos(int quantidade)
        {
            List<ProcessoInfo> lista = new List<ProcessoInfo>();
            Process[] todos;
            try { todos = Process.GetProcesses(); }
            catch { return lista; }

            foreach (Process p in todos)
            {
                try
                {
                    ProcessoInfo info = new ProcessoInfo();
                    info.Nome = p.ProcessName;
                    info.Pid = p.Id;
                    info.RamMb = p.WorkingSet64 / 1048576.0;
                    lista.Add(info);
                }
                catch { }
                finally { p.Dispose(); }
            }
            lista.Sort(delegate(ProcessoInfo a, ProcessoInfo b) { return b.RamMb.CompareTo(a.RamMb); });
            if (lista.Count > quantidade) lista.RemoveRange(quantidade, lista.Count - quantidade);
            return lista;
        }
    }

    internal static class Comandos
    {
        public static string Encontrar(string ficheiro)
        {
            string[] nomes = ficheiro.ToLowerInvariant() == "vercel.cmd"
                ? new string[] { "vercel.cmd", "vercel.exe", "vercel" }
                : new string[] { ficheiro };

            string caminho = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string parte in caminho.Split(';'))
            {
                string pasta = parte.Trim().Trim('"');
                if (pasta.Length == 0) continue;
                foreach (string nome in nomes)
                {
                    try
                    {
                        string candidato = Path.Combine(pasta, nome);
                        if (File.Exists(candidato)) return candidato;
                    }
                    catch { }
                }
            }

            List<string> conhecidos = new List<string>();
            if (ficheiro.ToLowerInvariant().Contains("gh"))
            {
                conhecidos.Add(@"C:\Program Files\GitHub CLI\gh.exe");
                conhecidos.Add(@"C:\Program Files (x86)\GitHub CLI\gh.exe");
            }
            else
            {
                conhecidos.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\vercel.cmd"));
                conhecidos.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\vercel"));
                conhecidos.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"nodejs\vercel.cmd"));
            }
            foreach (string candidato in conhecidos)
            {
                try { if (File.Exists(candidato)) return candidato; }
                catch { }
            }
            return null;
        }

        public static string Correr(string comando, int timeoutMs, string pastaTrabalho)
        {
            string temporario = Path.Combine(Path.GetTempPath(), "gestmypc-" + Guid.NewGuid().ToString("N") + ".cmd");
            try
            {
                File.WriteAllText(temporario, "@echo off\r\n" + comando + " 2>&1\r\n", Encoding.Default);

                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/d /s /c \"\"" + temporario + "\"\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                if (!string.IsNullOrEmpty(pastaTrabalho) && Directory.Exists(pastaTrabalho)) psi.WorkingDirectory = pastaTrabalho;

                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.Start();
                    Task<string> saida = Task.Factory.StartNew(delegate { return p.StandardOutput.ReadToEnd(); });
                    Task<string> erro = Task.Factory.StartNew(delegate { return p.StandardError.ReadToEnd(); });
                    bool terminou = p.WaitForExit(timeoutMs);
                    if (!terminou)
                    {
                        try { p.Kill(); } catch { }
                    }
                    string texto = "";
                    if (saida.Wait(3000)) texto += saida.Result;
                    if (erro.Wait(1000)) texto += erro.Result;
                    if (!terminou) texto += Environment.NewLine + "[tempo esgotado após " + (timeoutMs / 1000) + " s]";
                    return texto.Trim();
                }
            }
            catch (Exception ex)
            {
                return "[erro] " + ex.Message;
            }
            finally
            {
                try { if (File.Exists(temporario)) File.Delete(temporario); } catch { }
            }
        }

        public static string PrimeiraLinha(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            string[] linhas = texto.Replace("\r", "").Split('\n');
            foreach (string linha in linhas)
            {
                if (linha.Trim().Length > 0) return linha.Trim();
            }
            return "";
        }

        public static bool PrefixoValido(string comando, string prefixo)
        {
            if (string.IsNullOrEmpty(comando)) return false;
            string c = comando.Trim();
            if (string.Equals(c, prefixo, StringComparison.OrdinalIgnoreCase)) return true;
            return c.StartsWith(prefixo + " ", StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class Movimento
    {
        public string Origem;
        public string Categoria;
        public string Destino;
        public long Tamanho;
    }

    internal static class Organizador
    {
        public static string PastaRegistos()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GestMyPC");
        }

        public static Dictionary<string, string> Mapa()
        {
            Dictionary<string, string> mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Adicionar(mapa, "Imagens", ".jpg .jpeg .png .gif .bmp .webp .svg .heic .tif .tiff .ico .raw");
            Adicionar(mapa, "Documentos", ".pdf .doc .docx .xls .xlsx .ppt .pptx .txt .rtf .odt .ods .csv .md .epub .pages .numbers");
            Adicionar(mapa, "Vídeo", ".mp4 .mkv .avi .mov .wmv .webm .flv .m4v");
            Adicionar(mapa, "Áudio", ".mp3 .wav .flac .ogg .m4a .aac .wma");
            Adicionar(mapa, "Instaladores", ".exe .msi .msix .appx .iso .img");
            Adicionar(mapa, "Arquivos", ".zip .rar .7z .tar .gz .bz2 .xz");
            Adicionar(mapa, "Código", ".js .ts .html .htm .css .json .py .cs .ps1 .bat .cmd .sh .sql .php .java .c .cpp .h .xml .yml .yaml");
            Adicionar(mapa, "Atalhos", ".lnk .url");
            return mapa;
        }

        private static void Adicionar(Dictionary<string, string> mapa, string categoria, string extensoes)
        {
            foreach (string extensao in extensoes.Split(' '))
            {
                if (extensao.Trim().Length > 0) mapa[extensao.Trim()] = categoria;
            }
        }

        public static string PastaBase(string chave)
        {
            switch (chave)
            {
                case "Desktop": return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                case "Downloads": return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                case "Documents": return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                case "Pictures": return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                default: return "";
            }
        }

        public static List<string> CategoriasTodas()
        {
            return new List<string>(new string[] { "Imagens", "Documentos", "Vídeo", "Áudio", "Instaladores", "Arquivos", "Código", "Atalhos" });
        }

        public static List<Movimento> Planear(string pastaBase, List<string> categorias, string destinoNome, bool incluirOutros, List<string> avisos)
        {
            List<Movimento> plano = new List<Movimento>();
            if (string.IsNullOrEmpty(pastaBase) || !Directory.Exists(pastaBase))
            {
                if (avisos != null) avisos.Add("Pasta inexistente: " + pastaBase);
                return plano;
            }

            Dictionary<string, string> mapa = Mapa();
            string[] ficheiros;
            try { ficheiros = Directory.GetFiles(pastaBase); }
            catch (Exception ex)
            {
                if (avisos != null) avisos.Add("Sem acesso a " + pastaBase + ": " + ex.Message);
                return plano;
            }

            foreach (string origem in ficheiros)
            {
                try
                {
                    FileInfo f = new FileInfo(origem);
                    if (f.Name.StartsWith(".")) continue;
                    if (string.Equals(f.Name, "desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(f.Name, "Thumbs.db", StringComparison.OrdinalIgnoreCase)) continue;
                    if ((f.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden) continue;
                    if ((f.Attributes & FileAttributes.System) == FileAttributes.System) continue;

                    string extensao = f.Extension.ToLowerInvariant();
                    string categoria;
                    if (!mapa.TryGetValue(extensao, out categoria))
                    {
                        if (!incluirOutros) continue;
                        categoria = "Outros";
                    }
                    if (categoria != "Outros" && categorias != null && !categorias.Contains(categoria)) continue;

                    string pastaDestino = Path.Combine(pastaBase, destinoNome, categoria);
                    string alvo = DestinoUnico(pastaDestino, f.Name);

                    Movimento m = new Movimento();
                    m.Origem = f.FullName;
                    m.Categoria = categoria;
                    m.Destino = alvo;
                    m.Tamanho = f.Length;
                    plano.Add(m);
                }
                catch { }
            }

            plano.Sort(delegate(Movimento a, Movimento b)
            {
                int cat = string.Compare(a.Categoria, b.Categoria, StringComparison.CurrentCultureIgnoreCase);
                if (cat != 0) return cat;
                return string.Compare(a.Origem, b.Origem, StringComparison.CurrentCultureIgnoreCase);
            });
            return plano;
        }

        private static string DestinoUnico(string pasta, string nome)
        {
            string alvo = Path.Combine(pasta, nome);
            if (!File.Exists(alvo)) return alvo;
            string baseNome = Path.GetFileNameWithoutExtension(nome);
            string extensao = Path.GetExtension(nome);
            alvo = Path.Combine(pasta, baseNome + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + extensao);
            return alvo;
        }

        public static string Executar(List<Movimento> plano, out int movidos, out int falhas)
        {
            movidos = 0;
            falhas = 0;
            string pastaLog = PastaRegistos();
            try { Directory.CreateDirectory(pastaLog); }
            catch (Exception ex) { return "[erro] " + ex.Message; }

            string log = Path.Combine(pastaLog, "organizar-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".tsv");
            foreach (Movimento m in plano)
            {
                try
                {
                    string pastaDestino = Path.GetDirectoryName(m.Destino);
                    if (!Directory.Exists(pastaDestino)) Directory.CreateDirectory(pastaDestino);
                    string alvo = File.Exists(m.Destino) ? DestinoUnico(pastaDestino, Path.GetFileName(m.Destino)) : m.Destino;
                    File.Move(m.Origem, alvo);
                    File.AppendAllText(log, m.Origem + "\t" + alvo + Environment.NewLine, new UTF8Encoding(false));
                    movidos++;
                }
                catch
                {
                    falhas++;
                }
            }
            return log;
        }

        public static int Desfazer(out string mensagem)
        {
            int total = 0;
            mensagem = "";
            string pastaLog = PastaRegistos();
            if (!Directory.Exists(pastaLog))
            {
                mensagem = "Sem registos para desfazer.";
                return 0;
            }

            string[] logs = Directory.GetFiles(pastaLog, "organizar-*.tsv");
            if (logs.Length == 0)
            {
                mensagem = "Sem registos para desfazer.";
                return 0;
            }

            Array.Sort(logs);
            string ultimo = logs[logs.Length - 1];
            try
            {
                string[] linhas = File.ReadAllLines(ultimo, Encoding.UTF8);
                for (int i = linhas.Length - 1; i >= 0; i--)
                {
                    if (string.IsNullOrEmpty(linhas[i])) continue;
                    string[] partes = linhas[i].Split(new char[] { '\t' }, 2);
                    if (partes.Length != 2) continue;
                    string origem = partes[0];
                    string atual = partes[1];
                    if (File.Exists(atual) && !File.Exists(origem))
                    {
                        string pastaOrigem = Path.GetDirectoryName(origem);
                        if (!Directory.Exists(pastaOrigem)) Directory.CreateDirectory(pastaOrigem);
                        File.Move(atual, origem);
                        total++;
                    }
                }
                File.Move(ultimo, Path.ChangeExtension(ultimo, ".desfeito"));
                mensagem = "Desfeitos " + total + " movimentos.";
            }
            catch (Exception ex)
            {
                mensagem = "Falha ao desfazer: " + ex.Message;
            }
            return total;
        }

        public static string ResumoPlano(List<Movimento> plano, string pastaBase, string destinoNome, List<string> avisos)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Gest My PC - plano de organizacao");
            sb.AppendLine("Pasta: " + pastaBase);
            sb.AppendLine("Destino: " + Path.Combine(pastaBase, destinoNome));
            sb.AppendLine("Ficheiros: " + plano.Count);
            if (avisos != null)
            {
                foreach (string aviso in avisos) sb.AppendLine("Aviso: " + aviso);
            }
            sb.AppendLine();
            string categoriaAtual = "";
            foreach (Movimento m in plano)
            {
                if (m.Categoria != categoriaAtual)
                {
                    categoriaAtual = m.Categoria;
                    sb.AppendLine("[" + categoriaAtual + "]");
                }
                sb.AppendLine("  " + Path.GetFileName(m.Origem) + "  ->  " + m.Destino);
            }
            return sb.ToString();
        }
    }

    internal static class Relatorio
    {
        public static string Gerar()
        {
            StringBuilder sb = new StringBuilder();
            double totalRam, livreRam;
            Info.Ram(out totalRam, out livreRam);

            sb.AppendLine("Gest My PC - relatorio");
            sb.AppendLine("Gerado: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();
            sb.AppendLine("[Sistema]");
            sb.AppendLine("Maquina:    " + Info.NomeMaquina());
            sb.AppendLine("Utilizador: " + Info.Utilizador());
            sb.AppendLine("SO:         " + Info.Sistema());
            sb.AppendLine("CPU:        " + Info.Cpu());
            sb.AppendLine("Nucleos:    " + Info.Nucleos());
            sb.AppendLine("RAM:        " + string.Format(CultureInfo.InvariantCulture, "{0:0.0} GB total / {1:0.0} GB livre", totalRam, livreRam));
            sb.AppendLine("Uptime:     " + Info.Uptime());
            sb.AppendLine("IPv4:       " + Info.IpPrincipal());
            sb.AppendLine();

            sb.AppendLine("[Discos]");
            foreach (Disco d in Info.Discos())
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}  {1}  {2:0.0} GB total  {3:0.0} GB livres ({4}%)",
                    d.Unidade, d.Tipo, d.TotalGb, d.LivreGb, d.PercentagemLivre));
            }
            sb.AppendLine();

            sb.AppendLine("[Top processos por RAM]");
            foreach (ProcessoInfo p in Info.Processos(10))
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-28} PID {1,-7} {2,8:0.0} MB", p.Nome, p.Pid, p.RamMb));
            }
            sb.AppendLine();

            string casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string gh = Comandos.Encontrar("gh.exe");
            sb.AppendLine("[GitHub CLI]");
            sb.AppendLine("Caminho: " + (gh == null ? "nao encontrado" : gh));
            if (gh != null)
            {
                sb.AppendLine("--- gh --version ---");
                sb.AppendLine(Comandos.Correr("gh --version", 20000, casa));
                sb.AppendLine("--- gh auth status ---");
                sb.AppendLine(Comandos.Correr("gh auth status", 25000, casa));
            }
            sb.AppendLine();

            string vercel = Comandos.Encontrar("vercel.cmd");
            sb.AppendLine("[Vercel CLI]");
            sb.AppendLine("Caminho: " + (vercel == null ? "nao encontrado" : vercel));
            if (vercel != null)
            {
                sb.AppendLine("--- vercel --version ---");
                sb.AppendLine(Comandos.Correr("vercel --version", 25000, casa));
                sb.AppendLine("--- vercel whoami ---");
                sb.AppendLine(Comandos.Correr("vercel whoami", 30000, casa));
            }
            sb.AppendLine();

            sb.AppendLine("[Organizacao]");
            sb.AppendLine("Pastas suportadas: Desktop, Downloads, Documents, Pictures");
            sb.AppendLine("Destino: Organizado\\<Categoria>");
            sb.AppendLine("Registos: " + Organizador.PastaRegistos());
            return sb.ToString();
        }
    }

    internal sealed class Janela : Form
    {
        private readonly Dictionary<string, Button> botoesNav = new Dictionary<string, Button>();
        private readonly Dictionary<string, Control> paineis = new Dictionary<string, Control>();
        private Panel hospedeiro;
        private TextBox saida;
        private Label estadoRodape;
        private Label estadoGh;
        private Label estadoVercel;
        private Label labSistema;
        private Label labCpu;
        private Label labRam;
        private Label labUptime;
        private Label labRede;
        private Label labDiscos;
        private ListView listaDiscos;
        private ListView listaProcessos;
        private ListView listaOrganizar;
        private ListView listaVariantes;
        private TextBox txtDestino;
        private TextBox txtPastaVercel;
        private TextBox txtGhLivre;
        private TextBox txtVercelLivre;
        private Button btnOrganizar;
        private Label labOrganizar;
        private CheckBox chkIncluirOutros;
        private bool ocupado;
        private List<Movimento> planoAtual = new List<Movimento>();

        public Janela()
        {
            Text = "Gest My PC";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1180, 820);
            MinimumSize = new Size(980, 680);
            BackColor = Cores.Fundo;
            ForeColor = Cores.Texto;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.Dpi;
            Icon = SystemIcons.Application;
            KeyPreview = true;

            Construir();
            IrPara("pc");
            AtualizarPc();
            DetetarFerramentas();

            Shown += delegate { Escrever("Gest My PC pronto. Escolhe um módulo ou usa os botões de ação."); };
        }

        private void Construir()
        {
            TableLayoutPanel raiz = new TableLayoutPanel();
            raiz.Dock = DockStyle.Fill;
            raiz.ColumnCount = 1;
            raiz.RowCount = 4;
            raiz.BackColor = Cores.Fundo;
            raiz.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            raiz.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            raiz.RowStyles.Add(new RowStyle(SizeType.Absolute, 232));
            Controls.Add(raiz);

            raiz.Controls.Add(ConstruirCabecalho(), 0, 0);
            raiz.Controls.Add(ConstruirNavegacao(), 0, 1);

            hospedeiro = new Panel();
            hospedeiro.Dock = DockStyle.Fill;
            hospedeiro.Padding = new Padding(14, 10, 14, 10);
            hospedeiro.BackColor = Cores.Fundo;
            raiz.Controls.Add(hospedeiro, 0, 2);

            raiz.Controls.Add(ConstruirRodape(), 0, 3);

            paineis["pc"] = ConstruirPc();
            paineis["gh"] = ConstruirGh();
            paineis["vercel"] = ConstruirVercel();
            paineis["organizar"] = ConstruirOrganizar();
            paineis["variantes"] = ConstruirVariantes();
            foreach (Control c in paineis.Values)
            {
                c.Dock = DockStyle.Fill;
                c.Visible = false;
                hospedeiro.Controls.Add(c);
            }
        }

        private Control ConstruirCabecalho()
        {
            Panel cabecalho = new Panel();
            cabecalho.Dock = DockStyle.Fill;
            cabecalho.BackColor = Cores.Painel;
            cabecalho.Padding = new Padding(18, 10, 18, 6);

            Label titulo = new Label();
            titulo.Text = "Gest My PC";
            titulo.Font = new Font("Segoe UI Semibold", 18f, FontStyle.Bold, GraphicsUnit.Point);
            titulo.ForeColor = Cores.Texto;
            titulo.AutoSize = true;
            titulo.Location = new Point(18, 8);
            cabecalho.Controls.Add(titulo);

            Label sub = new Label();
            sub.Text = "PC  ·  GitHub CLI  ·  Vercel CLI  ·  Organizar";
            sub.Font = new Font("Segoe UI", 8.5f);
            sub.ForeColor = Cores.Suave;
            sub.AutoSize = true;
            sub.Location = new Point(20, 42);
            cabecalho.Controls.Add(sub);

            FlowLayoutPanel chips = new FlowLayoutPanel();
            chips.Dock = DockStyle.Right;
            chips.Width = 470;
            chips.FlowDirection = FlowDirection.LeftToRight;
            chips.WrapContents = false;
            chips.Padding = new Padding(0, 16, 0, 0);
            chips.BackColor = Cores.Painel;

            estadoGh = NovoRotulo("GitHub CLI: a detetar…", Cores.Suave);
            estadoVercel = NovoRotulo("Vercel CLI: a detetar…", Cores.Suave);
            Label nota = NovoRotulo("sem administrador", Cores.Fraco);
            chips.Controls.Add(estadoGh);
            chips.Controls.Add(estadoVercel);
            chips.Controls.Add(nota);
            cabecalho.Controls.Add(chips);
            return cabecalho;
        }

        private Control ConstruirNavegacao()
        {
            FlowLayoutPanel nav = new FlowLayoutPanel();
            nav.Dock = DockStyle.Fill;
            nav.Padding = new Padding(12, 6, 12, 6);
            nav.BackColor = Color.FromArgb(15, 21, 28);
            nav.WrapContents = false;

            string[,] itens = new string[,] {
                { "pc", "Este PC" },
                { "gh", "GitHub CLI" },
                { "vercel", "Vercel CLI" },
                { "organizar", "Organizar" },
                { "variantes", "Variantes" }
            };
            for (int i = 0; i < itens.GetLength(0); i++)
            {
                string chave = itens[i, 0];
                Button b = new Button();
                b.Text = itens[i, 1];
                b.AutoSize = true;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0;
                b.BackColor = Color.FromArgb(15, 21, 28);
                b.ForeColor = Cores.Suave;
                b.Font = new Font("Segoe UI Semibold", 9.5f);
                b.Padding = new Padding(14, 5, 14, 5);
                b.Margin = new Padding(0, 0, 2, 0);
                b.Cursor = Cursors.Hand;
                b.Click += delegate { IrPara(chave); };
                nav.Controls.Add(b);
                botoesNav[chave] = b;
            }
            return nav;
        }

        private Control ConstruirRodape()
        {
            Panel rodape = new Panel();
            rodape.Dock = DockStyle.Fill;
            rodape.BackColor = Color.FromArgb(9, 14, 19);
            rodape.Padding = new Padding(14, 8, 14, 10);

            Panel topo = new Panel();
            topo.Dock = DockStyle.Top;
            topo.Height = 26;
            Label titulo = NovoRotulo("Resultado", Cores.Texto);
            titulo.Font = new Font("Segoe UI Semibold", 9.5f);
            titulo.Location = new Point(2, 2);
            topo.Controls.Add(titulo);

            estadoRodape = NovoRotulo("Pronto.", Cores.Suave);
            estadoRodape.AutoSize = false;
            estadoRodape.Dock = DockStyle.Right;
            estadoRodape.TextAlign = ContentAlignment.MiddleRight;
            estadoRodape.Width = 420;
            topo.Controls.Add(estadoRodape);

            FlowLayoutPanel botoes = new FlowLayoutPanel();
            botoes.Dock = DockStyle.Bottom;
            botoes.Height = 34;
            botoes.FlowDirection = FlowDirection.LeftToRight;
            botoes.WrapContents = false;
            botoes.BackColor = rodape.BackColor;
            botoes.Controls.Add(Botao("Copiar", delegate { CopiarSaida(); }));
            botoes.Controls.Add(Botao("Guardar", delegate { GuardarSaida(); }));
            botoes.Controls.Add(Botao("Limpar", delegate { saida.Clear(); }));
            botoes.Controls.Add(Botao("Pasta de registos", delegate { AbrirPasta(Organizador.PastaRegistos()); }));

            saida = new TextBox();
            saida.Multiline = true;
            saida.ReadOnly = true;
            saida.ScrollBars = ScrollBars.Both;
            saida.WordWrap = false;
            saida.Dock = DockStyle.Fill;
            saida.BackColor = Color.FromArgb(10, 15, 20);
            saida.ForeColor = Color.FromArgb(207, 227, 245);
            saida.BorderStyle = BorderStyle.FixedSingle;
            saida.Font = new Font("Cascadia Mono", 9f);
            if (saida.Font.Name != "Cascadia Mono") saida.Font = new Font("Consolas", 9f);

            rodape.Controls.Add(saida);
            rodape.Controls.Add(botoes);
            rodape.Controls.Add(topo);
            return rodape;
        }

        private Control ConstruirPc()
        {
            TableLayoutPanel pc = new TableLayoutPanel();
            pc.ColumnCount = 1;
            pc.RowCount = 4;
            pc.BackColor = Cores.Fundo;
            pc.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
            pc.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            pc.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            pc.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

            FlowLayoutPanel cartoes = new FlowLayoutPanel();
            cartoes.Dock = DockStyle.Fill;
            cartoes.AutoScroll = true;
            cartoes.WrapContents = false;
            cartoes.BackColor = Cores.Fundo;
            cartoes.Padding = new Padding(0, 0, 0, 4);
            cartoes.Controls.Add(Cartao("Sistema", out labSistema, Cores.Verde));
            cartoes.Controls.Add(Cartao("CPU", out labCpu, Cores.Verde));
            cartoes.Controls.Add(Cartao("RAM", out labRam, Cores.Verde));
            cartoes.Controls.Add(Cartao("Uptime", out labUptime, Cores.Azul));
            cartoes.Controls.Add(Cartao("IPv4", out labRede, Cores.Azul));
            cartoes.Controls.Add(Cartao("Discos", out labDiscos, Cores.Roxo));
            pc.Controls.Add(cartoes, 0, 0);

            FlowLayoutPanel acoes = new FlowLayoutPanel();
            acoes.Dock = DockStyle.Fill;
            acoes.WrapContents = false;
            acoes.BackColor = Cores.Fundo;
            acoes.Controls.Add(Botao("Atualizar", delegate { AtualizarPc(); }));
            acoes.Controls.Add(Botao("Gestor de tarefas", delegate { Abrir("taskmgr.exe", ""); }));
            acoes.Controls.Add(Botao("Definições", delegate { Abrir("ms-settings:", ""); }));
            acoes.Controls.Add(Botao("Pasta Temp", delegate { Abrir("explorer.exe", Path.GetTempPath()); }));
            acoes.Controls.Add(Botao("Limpar cache DNS", delegate { FlushDns(); }));
            acoes.Controls.Add(Botao("Relatório .txt", delegate { GerarRelatorioInterativo(); }));
            pc.Controls.Add(acoes, 0, 1);

            TableLayoutPanel listas = new TableLayoutPanel();
            listas.Dock = DockStyle.Fill;
            listas.ColumnCount = 2;
            listas.RowCount = 1;
            listas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            listas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            listas.BackColor = Cores.Fundo;

            Panel painelDiscos = PainelLista("Discos", out listaDiscos);
            listaDiscos.Columns.Add("Unidade", 74);
            listaDiscos.Columns.Add("Tipo", 84);
            listaDiscos.Columns.Add("Total", 84, HorizontalAlignment.Right);
            listaDiscos.Columns.Add("Livre", 84, HorizontalAlignment.Right);
            listaDiscos.Columns.Add("Livre %", 70, HorizontalAlignment.Right);

            Panel painelProcessos = PainelLista("Processos (top 15 por RAM)", out listaProcessos);
            listaProcessos.Columns.Add("Processo", 230);
            listaProcessos.Columns.Add("PID", 70, HorizontalAlignment.Right);
            listaProcessos.Columns.Add("RAM MB", 90, HorizontalAlignment.Right);

            listas.Controls.Add(painelDiscos, 0, 0);
            listas.Controls.Add(painelProcessos, 1, 0);
            pc.Controls.Add(listas, 0, 2);

            Label nota = NovoRotulo("Leitura local, sem administrador. O flush DNS e a lista de processos não alteram ficheiros.", Cores.Fraco);
            nota.Dock = DockStyle.Fill;
            nota.TextAlign = ContentAlignment.MiddleLeft;
            pc.Controls.Add(nota, 0, 3);
            return pc;
        }

        private Control ConstruirGh()
        {
            TableLayoutPanel gh = new TableLayoutPanel();
            gh.ColumnCount = 1;
            gh.RowCount = 4;
            gh.BackColor = Cores.Fundo;
            gh.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            gh.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            gh.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            gh.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Panel status = new Panel();
            status.Dock = DockStyle.Fill;
            status.BackColor = Cores.Painel;
            status.Padding = new Padding(14, 8, 14, 8);
            Label titulo = NovoRotulo("GitHub CLI", Cores.Texto);
            titulo.Font = new Font("Segoe UI Semibold", 11f);
            titulo.Location = new Point(14, 8);
            status.Controls.Add(titulo);
            Label detalhe = NovoRotulo("A detetar gh…", Cores.Suave);
            detalhe.Name = "ghDetalhe";
            detalhe.AutoSize = false;
            detalhe.Location = new Point(16, 32);
            detalhe.Size = new Size(700, 24);
            status.Controls.Add(detalhe);
            FlowLayoutPanel statusBotoes = new FlowLayoutPanel();
            statusBotoes.Dock = DockStyle.Right;
            statusBotoes.Width = 430;
            statusBotoes.FlowDirection = FlowDirection.LeftToRight;
            statusBotoes.WrapContents = false;
            statusBotoes.Padding = new Padding(0, 12, 0, 0);
            statusBotoes.Controls.Add(Botao("Versão", delegate { Executar("gh --version", "gh --version", true); }));
            statusBotoes.Controls.Add(Botao("Autenticação", delegate { Executar("gh auth status", "gh auth status", true); }));
            statusBotoes.Controls.Add(Botao("Abrir terminal", delegate { AbrirTerminal(Casa(), "gh auth status"); }));
            status.Controls.Add(statusBotoes);
            gh.Controls.Add(status, 0, 0);

            FlowLayoutPanel acoes = new FlowLayoutPanel();
            acoes.Dock = DockStyle.Fill;
            acoes.WrapContents = true;
            acoes.BackColor = Cores.Fundo;
            acoes.Controls.Add(Botao("Estado", delegate { Executar("gh status", "gh status", true); }));
            acoes.Controls.Add(Botao("Repositórios", delegate { Executar("gh repo list", "gh repo list --limit 20", true); }));
            acoes.Controls.Add(Botao("Pull requests", delegate { Executar("gh pr list", "gh pr list", true); }));
            acoes.Controls.Add(Botao("Issues", delegate { Executar("gh issue list", "gh issue list", true); }));
            acoes.Controls.Add(Botao("Releases", delegate { Executar("gh release list", "gh release list", true); }));
            acoes.Controls.Add(Botao("Workflows", delegate { Executar("gh workflow list", "gh workflow list", true); }));
            acoes.Controls.Add(Botao("Gists", delegate { Executar("gh gist list", "gh gist list", true); }));
            acoes.Controls.Add(Botao("Utilizador", delegate { Executar("gh api user", "gh api user --jq \".login\"", true); }));
            acoes.Controls.Add(Botao("Login", delegate { AbrirTerminal(Casa(), "gh auth login"); }));
            gh.Controls.Add(acoes, 0, 1);

            Panel entrada = new Panel();
            entrada.Dock = DockStyle.Fill;
            entrada.BackColor = Cores.Fundo;
            Label prefixo = NovoRotulo("gh", Cores.Verde);
            prefixo.Font = new Font("Cascadia Mono", 10f, FontStyle.Bold);
            prefixo.Location = new Point(0, 12);
            prefixo.AutoSize = true;
            entrada.Controls.Add(prefixo);
            txtGhLivre = new TextBox();
            txtGhLivre.Font = new Font("Cascadia Mono", 9.5f);
            txtGhLivre.BackColor = Color.FromArgb(12, 18, 24);
            txtGhLivre.ForeColor = Cores.Texto;
            txtGhLivre.BorderStyle = BorderStyle.FixedSingle;
            txtGhLivre.Location = new Point(32, 8);
            txtGhLivre.Width = 620;
            txtGhLivre.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            entrada.Controls.Add(txtGhLivre);
            Button correr = Botao("Executar", delegate { ExecutarGhLivre(); });
            correr.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            correr.Location = new Point(670, 6);
            entrada.Controls.Add(correr);
            gh.Controls.Add(entrada, 0, 2);

            Label nota = NovoRotulo("Comandos interativos (login, create, merge) precisam de terminal. O HTML só copia; o EXE executa e mostra a saída.", Cores.Suave);
            nota.Dock = DockStyle.Fill;
            nota.TextAlign = ContentAlignment.MiddleLeft;
            nota.Padding = new Padding(2, 8, 2, 0);
            gh.Controls.Add(nota, 0, 3);
            return gh;
        }

        private Control ConstruirVercel()
        {
            TableLayoutPanel vc = new TableLayoutPanel();
            vc.ColumnCount = 1;
            vc.RowCount = 5;
            vc.BackColor = Cores.Fundo;
            vc.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            vc.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            vc.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            vc.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            vc.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Panel status = new Panel();
            status.Dock = DockStyle.Fill;
            status.BackColor = Cores.Painel;
            status.Padding = new Padding(14, 8, 14, 8);
            Label titulo = NovoRotulo("Vercel CLI", Cores.Texto);
            titulo.Font = new Font("Segoe UI Semibold", 11f);
            titulo.Location = new Point(14, 8);
            status.Controls.Add(titulo);
            Label detalhe = NovoRotulo("A detetar vercel…", Cores.Suave);
            detalhe.Name = "vercelDetalhe";
            detalhe.AutoSize = false;
            detalhe.Location = new Point(16, 32);
            detalhe.Size = new Size(700, 24);
            status.Controls.Add(detalhe);
            FlowLayoutPanel statusBotoes = new FlowLayoutPanel();
            statusBotoes.Dock = DockStyle.Right;
            statusBotoes.Width = 430;
            statusBotoes.FlowDirection = FlowDirection.LeftToRight;
            statusBotoes.WrapContents = false;
            statusBotoes.Padding = new Padding(0, 12, 0, 0);
            statusBotoes.Controls.Add(Botao("Versão", delegate { Executar("vercel --version", "vercel --version", true); }));
            statusBotoes.Controls.Add(Botao("Quem sou", delegate { Executar("vercel whoami", "vercel whoami", true); }));
            statusBotoes.Controls.Add(Botao("Abrir terminal", delegate { AbrirTerminal(PastaVercel(), "vercel whoami"); }));
            status.Controls.Add(statusBotoes);
            vc.Controls.Add(status, 0, 0);

            FlowLayoutPanel acoes = new FlowLayoutPanel();
            acoes.Dock = DockStyle.Fill;
            acoes.WrapContents = true;
            acoes.BackColor = Cores.Fundo;
            acoes.Controls.Add(Botao("Equipas", delegate { ExecutarVercel("vercel teams ls"); }));
            acoes.Controls.Add(Botao("Projetos", delegate { ExecutarVercel("vercel projects ls"); }));
            acoes.Controls.Add(Botao("Deployments", delegate { ExecutarVercel("vercel ls"); }));
            acoes.Controls.Add(Botao("Variáveis", delegate { ExecutarVercel("vercel env ls"); }));
            acoes.Controls.Add(Botao("Domínios", delegate { ExecutarVercel("vercel domains ls"); }));
            acoes.Controls.Add(Botao("Ligar pasta", delegate { ExecutarVercel("vercel link"); }));
            acoes.Controls.Add(Botao("Pull", delegate { ExecutarVercel("vercel pull"); }));
            vc.Controls.Add(acoes, 0, 1);

            Panel pasta = new Panel();
            pasta.Dock = DockStyle.Fill;
            pasta.BackColor = Cores.Fundo;
            Label rotulo = NovoRotulo("Pasta:", Cores.Suave);
            rotulo.Location = new Point(0, 10);
            rotulo.AutoSize = true;
            pasta.Controls.Add(rotulo);
            txtPastaVercel = new TextBox();
            txtPastaVercel.Font = new Font("Cascadia Mono", 9f);
            txtPastaVercel.BackColor = Color.FromArgb(12, 18, 24);
            txtPastaVercel.ForeColor = Cores.Texto;
            txtPastaVercel.BorderStyle = BorderStyle.FixedSingle;
            txtPastaVercel.Location = new Point(52, 6);
            txtPastaVercel.Width = 600;
            txtPastaVercel.Text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            pasta.Controls.Add(txtPastaVercel);
            Button escolher = Botao("Escolher…", delegate { EscolherPastaVercel(); });
            escolher.Location = new Point(660, 4);
            pasta.Controls.Add(escolher);
            Button abrir = Botao("Abrir", delegate { Abrir("explorer.exe", PastaVercel()); });
            abrir.Location = new Point(754, 4);
            pasta.Controls.Add(abrir);
            vc.Controls.Add(pasta, 0, 2);

            Panel entrada = new Panel();
            entrada.Dock = DockStyle.Fill;
            entrada.BackColor = Cores.Fundo;
            Label prefixo = NovoRotulo("vercel", Cores.Azul);
            prefixo.Font = new Font("Cascadia Mono", 10f, FontStyle.Bold);
            prefixo.Location = new Point(0, 12);
            prefixo.AutoSize = true;
            entrada.Controls.Add(prefixo);
            txtVercelLivre = new TextBox();
            txtVercelLivre.Font = new Font("Cascadia Mono", 9.5f);
            txtVercelLivre.BackColor = Color.FromArgb(12, 18, 24);
            txtVercelLivre.ForeColor = Cores.Texto;
            txtVercelLivre.BorderStyle = BorderStyle.FixedSingle;
            txtVercelLivre.Location = new Point(64, 8);
            txtVercelLivre.Width = 590;
            txtVercelLivre.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            entrada.Controls.Add(txtVercelLivre);
            Button correr = Botao("Executar", delegate { ExecutarVercelLivre(); });
            correr.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            correr.Location = new Point(670, 6);
            entrada.Controls.Add(correr);
            vc.Controls.Add(entrada, 0, 3);

            Label nota = NovoRotulo("`vercel ls`, `env` e `logs` usam a pasta indicada e precisam de um projeto ligado (vercel link). Deploy e logout pedem confirmação.", Cores.Suave);
            nota.Dock = DockStyle.Fill;
            nota.TextAlign = ContentAlignment.MiddleLeft;
            nota.Padding = new Padding(2, 8, 2, 0);
            vc.Controls.Add(nota, 0, 4);
            return vc;
        }

        private Control ConstruirOrganizar()
        {
            TableLayoutPanel org = new TableLayoutPanel();
            org.ColumnCount = 1;
            org.RowCount = 5;
            org.BackColor = Cores.Fundo;
            org.RowStyles.Add(new RowStyle(SizeType.Absolute, 108));
            org.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            org.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            org.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            org.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));

            TableLayoutPanel opcoes = new TableLayoutPanel();
            opcoes.Dock = DockStyle.Fill;
            opcoes.ColumnCount = 2;
            opcoes.RowCount = 1;
            opcoes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            opcoes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

            Panel pastas = new Panel();
            pastas.Dock = DockStyle.Fill;
            pastas.BackColor = Cores.Painel;
            pastas.Padding = new Padding(12, 8, 12, 8);
            Label rotuloPastas = NovoRotulo("Pastas base (só a superfície)", Cores.Suave);
            rotuloPastas.Location = new Point(12, 7);
            rotuloPastas.AutoSize = true;
            pastas.Controls.Add(rotuloPastas);
            FlowLayoutPanel caixas = new FlowLayoutPanel();
            caixas.Location = new Point(12, 32);
            caixas.Size = new Size(600, 64);
            caixas.WrapContents = true;
            caixas.BackColor = Cores.Painel;
            caixas.Controls.Add(Caixa("Desktop", true));
            caixas.Controls.Add(Caixa("Downloads", true));
            caixas.Controls.Add(Caixa("Documents", true));
            caixas.Controls.Add(Caixa("Pictures", false));
            pastas.Controls.Add(caixas);
            opcoes.Controls.Add(pastas, 0, 0);

            Panel destino = new Panel();
            destino.Dock = DockStyle.Fill;
            destino.BackColor = Cores.Painel;
            destino.Padding = new Padding(12, 8, 12, 8);
            Label rotuloDestino = NovoRotulo("Pasta de destino dentro de cada base", Cores.Suave);
            rotuloDestino.Location = new Point(12, 7);
            rotuloDestino.AutoSize = true;
            destino.Controls.Add(rotuloDestino);
            txtDestino = new TextBox();
            txtDestino.Text = "Organizado";
            txtDestino.Font = new Font("Segoe UI", 9.5f);
            txtDestino.BackColor = Color.FromArgb(12, 18, 24);
            txtDestino.ForeColor = Cores.Texto;
            txtDestino.BorderStyle = BorderStyle.FixedSingle;
            txtDestino.Location = new Point(15, 32);
            txtDestino.Width = 220;
            destino.Controls.Add(txtDestino);
            chkIncluirOutros = new CheckBox();
            chkIncluirOutros.Text = "Incluir “Outros”";
            chkIncluirOutros.ForeColor = Cores.Texto;
            chkIncluirOutros.AutoSize = true;
            chkIncluirOutros.Location = new Point(15, 60);
            destino.Controls.Add(chkIncluirOutros);
            opcoes.Controls.Add(destino, 1, 0);
            org.Controls.Add(opcoes, 0, 0);

            Panel categorias = new Panel();
            categorias.Dock = DockStyle.Fill;
            categorias.BackColor = Cores.Painel;
            categorias.Padding = new Padding(12, 6, 12, 6);
            Label rotuloCategorias = NovoRotulo("Categorias", Cores.Suave);
            rotuloCategorias.Location = new Point(12, 5);
            rotuloCategorias.AutoSize = true;
            categorias.Controls.Add(rotuloCategorias);
            FlowLayoutPanel caixasCat = new FlowLayoutPanel();
            caixasCat.Location = new Point(12, 28);
            caixasCat.Size = new Size(1100, 40);
            caixasCat.WrapContents = false;
            caixasCat.BackColor = Cores.Painel;
            foreach (string categoria in Organizador.CategoriasTodas())
            {
                CheckBox c = new CheckBox();
                c.Text = categoria;
                c.Tag = categoria;
                c.Checked = true;
                c.ForeColor = Cores.Texto;
                c.AutoSize = true;
                c.Margin = new Padding(0, 0, 12, 0);
                caixasCat.Controls.Add(c);
            }
            categorias.Controls.Add(caixasCat);
            org.Controls.Add(categorias, 0, 1);

            FlowLayoutPanel acoes = new FlowLayoutPanel();
            acoes.Dock = DockStyle.Fill;
            acoes.WrapContents = false;
            acoes.BackColor = Cores.Fundo;
            acoes.Controls.Add(Botao("Analisar", delegate { AnalisarOrganizacao(); }));
            btnOrganizar = Botao("Organizar…", delegate { OrganizarAgora(); });
            btnOrganizar.Enabled = false;
            acoes.Controls.Add(btnOrganizar);
            acoes.Controls.Add(Botao("Desfazer última", delegate { DesfazerOrganizacao(); }));
            acoes.Controls.Add(Botao("Abrir registos", delegate { AbrirPasta(Organizador.PastaRegistos()); }));
            labOrganizar = NovoRotulo("Nada analisado.", Cores.Suave);
            labOrganizar.AutoSize = true;
            labOrganizar.Margin = new Padding(12, 8, 0, 0);
            acoes.Controls.Add(labOrganizar);
            org.Controls.Add(acoes, 0, 2);

            Panel painelLista = PainelLista("Pré-visualização (nada é movido até confirmares)", out listaOrganizar);
            painelLista.Dock = DockStyle.Fill;
            listaOrganizar.Columns.Add("Ficheiro", 260);
            listaOrganizar.Columns.Add("Categoria", 110);
            listaOrganizar.Columns.Add("Destino", 430);
            listaOrganizar.Columns.Add("Tamanho", 90, HorizontalAlignment.Right);
            org.Controls.Add(painelLista, 0, 3);

            Label nota = NovoRotulo("Move apenas ficheiros soltos; ignora pastas, ocultos, desktop.ini e Thumbs.db. Colisões recebem data/hora. Tudo reversível pelo log em %LOCALAPPDATA%\\GestMyPC.", Cores.Suave);
            nota.Dock = DockStyle.Fill;
            nota.TextAlign = ContentAlignment.MiddleLeft;
            nota.Padding = new Padding(2, 6, 2, 0);
            org.Controls.Add(nota, 0, 4);
            return org;
        }

        private Control ConstruirVariantes()
        {
            TableLayoutPanel var = new TableLayoutPanel();
            var.ColumnCount = 1;
            var.RowCount = 4;
            var.BackColor = Cores.Fundo;
            var.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            var.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            var.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

            Label intro = NovoRotulo("O mesmo objetivo em quatro variantes. Os botões abaixo executam as versões combinadas.", Cores.Suave);
            intro.Dock = DockStyle.Fill;
            intro.TextAlign = ContentAlignment.MiddleLeft;
            var.Controls.Add(intro, 0, 0);

            FlowLayoutPanel acoes = new FlowLayoutPanel();
            acoes.Dock = DockStyle.Fill;
            acoes.WrapContents = false;
            acoes.BackColor = Cores.Fundo;
            acoes.Controls.Add(Botao("Versões (3)", delegate {
                Executar("Versões combinadas", "powershell -NoProfile -Command \"[string]$PSVersionTable.PSVersion\"\r\ngh --version\r\nvercel --version", true);
            }));
            acoes.Controls.Add(Botao("Identidade (3)", delegate {
                Executar("Identidade combinada", "whoami\r\ngh api user --jq \".login\"\r\nvercel whoami", true);
            }));
            acoes.Controls.Add(Botao("Projetos (2)", delegate {
                Executar("Projetos combinados", "gh repo list --limit 10\r\nvercel projects ls", true);
            }));
            acoes.Controls.Add(Botao("Estado (2)", delegate {
                Executar("Estado combinado", "gh status\r\nvercel ls", true);
            }));
            var.Controls.Add(acoes, 0, 1);

            Panel painel = PainelLista("Equivalências", out listaVariantes);
            painel.Dock = DockStyle.Fill;
            listaVariantes.Columns.Add("Objetivo", 170);
            listaVariantes.Columns.Add("HTML / JS", 230);
            listaVariantes.Columns.Add("PowerShell", 230);
            listaVariantes.Columns.Add("GitHub CLI", 240);
            listaVariantes.Columns.Add("Vercel CLI", 240);
            string[,] linhas = new string[,] {
                { "Saber versões", "navigator.userAgent", "$PSVersionTable", "gh --version", "vercel --version" },
                { "Autenticar", "—", "—", "gh auth login", "vercel login" },
                { "Ver identidade", "—", "whoami", "gh api user", "vercel whoami" },
                { "Listar repos/projetos", "—", "Get-ChildItem", "gh repo list", "vercel projects ls" },
                { "Publicar", "—", "—", "gh repo create --push", "vercel deploy --prod" },
                { "Ver estado", "navigator.onLine", "Get-Service", "gh status", "vercel ls" },
                { "Ver logs", "—", "Get-WinEvent", "gh run view --log", "vercel logs" },
                { "Segredos / env", "—", "$env:NOME", "gh secret list", "vercel env ls" },
                { "Limpeza local", "—", "GestMyPC.ps1 -Modulo pc", "—", "—" },
                { "Organizar pasta", "gera .ps1", "GestMyPC.ps1 -Modulo organizar", "—", "—" }
            };
            for (int i = 0; i < linhas.GetLength(0); i++)
            {
                ListViewItem item = new ListViewItem(new string[] {
                    linhas[i, 0], linhas[i, 1], linhas[i, 2], linhas[i, 3], linhas[i, 4]
                });
                listaVariantes.Items.Add(item);
            }
            var.Controls.Add(painel, 0, 2);

            Label nota = NovoRotulo("Regra: o HTML nunca executa. Quem executa é este EXE (sem admin) ou o script\\GestMyPC.ps1.", Cores.Fraco);
            nota.Dock = DockStyle.Fill;
            nota.TextAlign = ContentAlignment.MiddleLeft;
            var.Controls.Add(nota, 0, 3);
            return var;
        }

        /* ------------------------------ helpers UI ------------------------------ */

        private static Label NovoRotulo(string texto, Color cor)
        {
            Label l = new Label();
            l.Text = texto;
            l.ForeColor = cor;
            l.AutoSize = true;
            l.BackColor = Color.Transparent;
            return l;
        }

        private static Button Botao(string texto, EventHandler aoClicar)
        {
            Button b = new Button();
            b.Text = texto;
            b.AutoSize = true;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Cores.BordaForte;
            b.FlatAppearance.BorderSize = 1;
            b.BackColor = Cores.Painel2;
            b.ForeColor = Cores.Texto;
            b.Font = new Font("Segoe UI", 9f);
            b.Padding = new Padding(10, 4, 10, 4);
            b.Margin = new Padding(0, 0, 6, 6);
            b.Cursor = Cursors.Hand;
            if (aoClicar != null) b.Click += aoClicar;
            return b;
        }

        private static CheckBox Caixa(string texto, bool marcada)
        {
            CheckBox c = new CheckBox();
            c.Text = texto;
            c.Tag = texto;
            c.Checked = marcada;
            c.ForeColor = Cores.Texto;
            c.AutoSize = true;
            c.Margin = new Padding(0, 0, 14, 4);
            return c;
        }

        private static Panel Cartao(string titulo, out Label valor, Color cor)
        {
            Panel p = new Panel();
            p.Width = 182;
            p.Height = 92;
            p.BackColor = Cores.Painel;
            p.Margin = new Padding(0, 0, 8, 0);
            p.Padding = new Padding(11, 8, 11, 6);

            Panel barra = new Panel();
            barra.BackColor = cor;
            barra.Width = 3;
            barra.Dock = DockStyle.Left;
            p.Controls.Add(barra);

            Label t = NovoRotulo(titulo.ToUpperInvariant(), Cores.Suave);
            t.Font = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            t.Location = new Point(18, 9);
            p.Controls.Add(t);

            valor = new Label();
            valor.Text = "…";
            valor.ForeColor = Cores.Texto;
            valor.Font = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold);
            valor.AutoSize = false;
            valor.AutoEllipsis = true;
            valor.Location = new Point(18, 31);
            valor.Size = new Size(152, 48);
            p.Controls.Add(valor);
            return p;
        }

        private static Panel PainelLista(string titulo, out ListView lista)
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Fill;
            p.BackColor = Cores.Painel;
            p.Padding = new Padding(1);

            Label t = NovoRotulo(titulo, Cores.Suave);
            t.Dock = DockStyle.Top;
            t.Height = 26;
            t.Padding = new Padding(8, 5, 0, 0);
            t.BackColor = Cores.Painel;
            p.Controls.Add(t);

            lista = new ListView();
            lista.Dock = DockStyle.Fill;
            lista.View = View.Details;
            lista.FullRowSelect = true;
            lista.GridLines = false;
            lista.HideSelection = false;
            lista.BorderStyle = BorderStyle.None;
            lista.BackColor = Color.FromArgb(15, 21, 28);
            lista.ForeColor = Cores.Texto;
            lista.Font = new Font("Segoe UI", 9f);
            lista.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            p.Controls.Add(lista);
            return p;
        }

        private void IrPara(string chave)
        {
            foreach (KeyValuePair<string, Control> par in paineis)
            {
                par.Value.Visible = par.Key == chave;
            }
            foreach (KeyValuePair<string, Button> par in botoesNav)
            {
                bool ativo = par.Key == chave;
                par.Value.BackColor = ativo ? Cores.Painel2 : Color.FromArgb(15, 21, 28);
                par.Value.ForeColor = ativo ? CorModulo(par.Key) : Cores.Suave;
            }
            if (chave == "pc") AtualizarPc();
            if (chave == "organizar" && listaOrganizar.Items.Count == 0) AnalisarOrganizacao();
        }

        private static Color CorModulo(string chave)
        {
            switch (chave)
            {
                case "gh": return Cores.Roxo;
                case "vercel": return Cores.Azul;
                case "organizar": return Cores.Amarelo;
                case "variantes": return Cores.Verde;
                default: return Cores.Verde;
            }
        }

        /* ------------------------------ ações PC ------------------------------ */

        private void AtualizarPc()
        {
            try
            {
                labSistema.Text = Info.Sistema();
                labCpu.Text = Info.Cpu() + "\n" + Info.Nucleos() + " threads";
                double total, livre;
                Info.Ram(out total, out livre);
                labRam.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0.0} GB", total - livre, total);
                labUptime.Text = Info.Uptime();
                labRede.Text = Info.IpPrincipal();

                listaDiscos.Items.Clear();
                double totalGb = 0;
                double livreGb = 0;
                foreach (Disco d in Info.Discos())
                {
                    totalGb += d.TotalGb;
                    livreGb += d.LivreGb;
                    ListViewItem item = new ListViewItem(new string[] {
                        d.Unidade,
                        d.Tipo,
                        d.TotalGb.ToString("0.0", CultureInfo.InvariantCulture) + " GB",
                        d.LivreGb.ToString("0.0", CultureInfo.InvariantCulture) + " GB",
                        d.PercentagemLivre + "%"
                    });
                    if (d.PercentagemLivre < 12) item.ForeColor = Cores.Vermelho;
                    else if (d.PercentagemLivre < 25) item.ForeColor = Cores.Amarelo;
                    listaDiscos.Items.Add(item);
                }
                labDiscos.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} GB livres\nde {1:0.0} GB", livreGb, totalGb);

                listaProcessos.Items.Clear();
                foreach (ProcessoInfo p in Info.Processos(15))
                {
                    ListViewItem item = new ListViewItem(new string[] {
                        p.Nome,
                        p.Pid.ToString(CultureInfo.InvariantCulture),
                        p.RamMb.ToString("0.0", CultureInfo.InvariantCulture)
                    });
                    listaProcessos.Items.Add(item);
                }
            }
            catch (Exception ex)
            {
                labSistema.Text = "erro: " + ex.Message;
            }
        }

        private void FlushDns()
        {
            Escrever("");
            Escrever("=== Limpar cache DNS ===");
            Task.Factory.StartNew(delegate { return Comandos.Correr("ipconfig /flushdns", 20000, Casa()); })
                .ContinueWith(delegate(Task<string> t)
                {
                    string texto = t.IsFaulted ? "[erro] " + t.Exception.GetBaseException().Message : t.Result;
                    try { BeginInvoke(new Action(delegate { Escrever(string.IsNullOrEmpty(texto) ? "(sem saída)" : texto); })); }
                    catch (InvalidOperationException) { }
                });
        }

        private void GerarRelatorioInterativo()
        {
            SaveFileDialog dialogo = new SaveFileDialog();
            dialogo.Title = "Guardar relatório do Gest My PC";
            dialogo.Filter = "Texto (*.txt)|*.txt|Todos (*.*)|*.*";
            dialogo.FileName = "gestmypc-relatorio-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                File.WriteAllText(dialogo.FileName, Relatorio.Gerar(), new UTF8Encoding(false));
                Escrever("Relatório guardado em " + dialogo.FileName);
                MessageBox.Show(this, "Relatório escrito em:\n" + dialogo.FileName, "Gest My PC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Não foi possível escrever:\n" + ex.Message, "Gest My PC", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /* --------------------------- deteção e execução --------------------------- */

        private void DetetarFerramentas()
        {
            Task.Factory.StartNew(delegate
            {
                string gh = Comandos.Encontrar("gh.exe");
                string vc = Comandos.Encontrar("vercel.cmd");
                string casa = Casa();
                string ghInfo = gh == null
                    ? "gh: não encontrado no PATH"
                    : "gh: " + Comandos.PrimeiraLinha(Comandos.Correr("gh --version", 15000, casa));
                string vcInfo = vc == null
                    ? "vercel: não encontrado no PATH"
                    : "vercel: " + Comandos.PrimeiraLinha(Comandos.Correr("vercel --version", 25000, casa));
                return new string[] { ghInfo, vcInfo, gh == null ? "" : gh, vc == null ? "" : vc };
            }).ContinueWith(delegate(Task<string[]> t)
            {
                if (t.IsFaulted) return;
                string[] dados = t.Result;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        estadoGh.Text = "GitHub CLI: " + (dados[2].Length == 0 ? "não encontrado" : "pronto");
                        estadoVercel.Text = "Vercel CLI: " + (dados[3].Length == 0 ? "não encontrado" : "pronto");
                        estadoGh.ForeColor = dados[2].Length == 0 ? Cores.Vermelho : Cores.Verde;
                        estadoVercel.ForeColor = dados[3].Length == 0 ? Cores.Vermelho : Cores.Verde;
                        Label detalheGh = null;
                        Label detalheVc = null;
                        foreach (Control c in paineis["gh"].Controls) ProcuraRotulo(c, "ghDetalhe", ref detalheGh);
                        foreach (Control c in paineis["vercel"].Controls) ProcuraRotulo(c, "vercelDetalhe", ref detalheVc);
                        if (detalheGh != null) detalheGh.Text = dados[0] + (dados[2].Length > 0 ? "  ·  " + dados[2] : "");
                        if (detalheVc != null) detalheVc.Text = dados[1] + (dados[3].Length > 0 ? "  ·  " + dados[3] : "");
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        private static void ProcuraRotulo(Control raiz, string nome, ref Label encontrado)
        {
            if (encontrado != null) return;
            foreach (Control c in raiz.Controls)
            {
                Label l = c as Label;
                if (l != null && l.Name == nome) { encontrado = l; return; }
                if (c.Controls.Count > 0) ProcuraRotulo(c, nome, ref encontrado);
            }
        }

        private void ExecutarGhLivre()
        {
            string texto = (txtGhLivre.Text ?? "").Trim();
            if (!Comandos.PrefixoValido(texto, "gh"))
            {
                Escrever("[bloqueado] o comando tem de começar por gh.");
                return;
            }
            Executar(texto, texto, true);
        }

        private void ExecutarVercelLivre()
        {
            string texto = (txtVercelLivre.Text ?? "").Trim();
            if (!Comandos.PrefixoValido(texto, "vercel"))
            {
                Escrever("[bloqueado] o comando tem de começar por vercel.");
                return;
            }
            Executar(texto, texto, true);
        }

        private void ExecutarVercel(string comando)
        {
            if (comando.IndexOf("deploy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                comando.IndexOf("logout", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                DialogResult r = MessageBox.Show(this,
                    "O comando \"" + comando + "\" altera o estado da conta/produção.\n\nContinuar?",
                    "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (r != DialogResult.Yes) return;
            }
            Executar(comando, comando, false);
        }

        private void Executar(string rotulo, string comando, bool permitirMultiplos)
        {
            if (ocupado)
            {
                Escrever("[ocupado] espera pelo comando anterior terminar.");
                return;
            }
            ocupado = true;
            estadoRodape.Text = "A executar: " + rotulo;
            Escrever("");
            Escrever("=== " + rotulo + " ===");
            Escrever("> " + comando.Replace("\r\n", "\r\n> "));
            string pasta = PastaVercel();

            Task.Factory.StartNew(delegate
            {
                return Comandos.Correr(comando, 180000, pasta);
            }).ContinueWith(delegate(Task<string> t)
            {
                string resultado = t.IsFaulted
                    ? "[erro] " + t.Exception.GetBaseException().Message
                    : t.Result;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        Escrever(string.IsNullOrEmpty(resultado) ? "(sem saída)" : resultado);
                        ocupado = false;
                        estadoRodape.Text = "Pronto. " + DateTime.Now.ToString("HH:mm:ss");
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        private void Escrever(string texto)
        {
            if (saida == null) return;
            if (saida.InvokeRequired)
            {
                try { saida.BeginInvoke(new Action<string>(Escrever), texto); }
                catch (InvalidOperationException) { }
                return;
            }
            saida.AppendText(texto + Environment.NewLine);
            saida.SelectionStart = saida.TextLength;
            saida.ScrollToCaret();
        }

        private void CopiarSaida()
        {
            try
            {
                if (!string.IsNullOrEmpty(saida.Text)) Clipboard.SetText(saida.Text);
                estadoRodape.Text = "Saída copiada.";
            }
            catch (Exception ex)
            {
                estadoRodape.Text = "Não foi possível copiar: " + ex.Message;
            }
        }

        private void GuardarSaida()
        {
            SaveFileDialog dialogo = new SaveFileDialog();
            dialogo.Title = "Guardar saída";
            dialogo.Filter = "Texto (*.txt)|*.txt|Todos (*.*)|*.*";
            dialogo.FileName = "gestmypc-saida-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                File.WriteAllText(dialogo.FileName, saida.Text, new UTF8Encoding(false));
                estadoRodape.Text = "Guardado em " + dialogo.FileName;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Gest My PC", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /* ------------------------------ organizar ------------------------------ */

        private List<string> PastasSelecionadas()
        {
            List<string> pastas = new List<string>();
            foreach (Control c in paineis["organizar"].Controls)
            {
                foreach (CheckBox caixa in CaixasDe(c, "Desktop"))
                {
                    if (caixa.Checked) pastas.Add(caixa.Tag as string);
                }
            }
            return pastas;
        }

        private static List<CheckBox> CaixasDe(Control raiz, string primeiro)
        {
            List<CheckBox> lista = new List<CheckBox>();
            ProcuraCaixas(raiz, lista, primeiro, true);
            return lista;
        }

        private static void ProcuraCaixas(Control raiz, List<CheckBox> lista, string alvo, bool primeiroNivel)
        {
            foreach (Control c in raiz.Controls)
            {
                CheckBox caixa = c as CheckBox;
                if (caixa != null && caixa.Tag is string)
                {
                    string tag = (string)caixa.Tag;
                    if (tag == "Desktop" || tag == "Downloads" || tag == "Documents" || tag == "Pictures")
                        lista.Add(caixa);
                }
                if (c.Controls.Count > 0) ProcuraCaixas(c, lista, alvo, false);
            }
        }

        private List<string> CategoriasSelecionadas()
        {
            List<string> categorias = new List<string>();
            ProcuraCategorias(paineis["organizar"], categorias);
            return categorias;
        }

        private static void ProcuraCategorias(Control raiz, List<string> categorias)
        {
            foreach (Control c in raiz.Controls)
            {
                CheckBox caixa = c as CheckBox;
                if (caixa != null && caixa.Tag is string)
                {
                    string tag = (string)caixa.Tag;
                    if (Organizador.CategoriasTodas().Contains(tag) && caixa.Checked) categorias.Add(tag);
                }
                if (c.Controls.Count > 0) ProcuraCategorias(c, categorias);
            }
        }

        private string DestinoNome()
        {
            string texto = (txtDestino.Text ?? "").Trim();
            if (texto.Length == 0) texto = "Organizado";
            char[] invalidos = Path.GetInvalidFileNameChars();
            foreach (char c in invalidos) texto = texto.Replace(c.ToString(), "");
            texto = texto.Trim();
            return texto.Length == 0 ? "Organizado" : texto;
        }

        private void AnalisarOrganizacao()
        {
            List<string> chaves = PastasSelecionadas();
            if (chaves.Count == 0)
            {
                labOrganizar.Text = "Escolhe pelo menos uma pasta base.";
                return;
            }
            List<string> avisos = new List<string>();
            List<string> categorias = CategoriasSelecionadas();
            string destino = DestinoNome();
            planoAtual = new List<Movimento>();
            foreach (string chave in chaves)
            {
                string basePasta = Organizador.PastaBase(chave);
                planoAtual.AddRange(Organizador.Planear(basePasta, categorias, destino, chkIncluirOutros.Checked, avisos));
            }

            listaOrganizar.Items.Clear();
            long total = 0;
            foreach (Movimento m in planoAtual)
            {
                total += m.Tamanho;
                ListViewItem item = new ListViewItem(new string[] {
                    Path.GetFileName(m.Origem),
                    m.Categoria,
                    m.Destino,
                    (m.Tamanho / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB"
                });
                listaOrganizar.Items.Add(item);
            }
            btnOrganizar.Enabled = planoAtual.Count > 0;
            labOrganizar.Text = string.Format(CultureInfo.InvariantCulture,
                "{0} ficheiro(s) · {1:0.0} MB · {2} pasta(s){3}",
                planoAtual.Count, total / 1048576.0, chaves.Count,
                avisos.Count > 0 ? " · " + avisos.Count + " aviso(s)" : "");
            if (planoAtual.Count == 0)
            {
                Escrever("");
                Escrever("=== Organizar: análise ===");
                Escrever("Não há ficheiros para mover com as opções atuais.");
                foreach (string aviso in avisos) Escrever("Aviso: " + aviso);
            }
        }

        private void OrganizarAgora()
        {
            if (planoAtual.Count == 0) AnalisarOrganizacao();
            if (planoAtual.Count == 0)
            {
                MessageBox.Show(this, "Não há ficheiros no plano. Ajusta as pastas ou as categorias.", "Gest My PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DialogResult r = MessageBox.Show(this,
                "Mover " + planoAtual.Count + " ficheiro(s) para a pasta \"" + DestinoNome() + "\"?\n\n" +
                "Só ficheiros soltos, sem apagar nada. Podes desfazer depois.",
                "Confirmar organização", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;

            int movidos, falhas;
            string log = Organizador.Executar(planoAtual, out movidos, out falhas);
            Escrever("");
            Escrever("=== Organizar ===");
            Escrever("Movidos: " + movidos + " · falhas: " + falhas);
            Escrever("Registo: " + log);
            MessageBox.Show(this, "Movidos " + movidos + " ficheiro(s); " + falhas + " falha(s).\n\nRegisto:\n" + log,
                "Gest My PC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            AnalisarOrganizacao();
        }

        private void DesfazerOrganizacao()
        {
            DialogResult r = MessageBox.Show(this,
                "Desfazer a última organização?\n\nOs ficheiros voltam às pastas de origem quando ainda existirem.",
                "Desfazer", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
            string mensagem;
            int total = Organizador.Desfazer(out mensagem);
            Escrever("");
            Escrever("=== Desfazer organização ===");
            Escrever(mensagem);
            MessageBox.Show(this, mensagem, "Gest My PC", MessageBoxButtons.OK, MessageBoxIcon.Information);
            if (total > 0) AnalisarOrganizacao();
        }

        /* -------------------------------- diversos ------------------------------- */

        private static string Casa()
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        private string PastaVercel()
        {
            string texto = txtPastaVercel == null ? "" : (txtPastaVercel.Text ?? "").Trim();
            if (texto.Length == 0) return Casa();
            return texto;
        }

        private void EscolherPastaVercel()
        {
            FolderBrowserDialog dialogo = new FolderBrowserDialog();
            dialogo.Description = "Pasta do projeto Vercel (com .vercel ou package.json)";
            dialogo.SelectedPath = PastaVercel();
            if (dialogo.ShowDialog(this) == DialogResult.OK) txtPastaVercel.Text = dialogo.SelectedPath;
        }

        private void Abrir(string ficheiro, string argumentos)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(ficheiro, argumentos);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                Escrever("[erro] " + ex.Message);
            }
        }

        private void AbrirPasta(string pasta)
        {
            try
            {
                if (!Directory.Exists(pasta)) Directory.CreateDirectory(pasta);
                Abrir("explorer.exe", pasta);
            }
            catch (Exception ex)
            {
                Escrever("[erro] " + ex.Message);
            }
        }

        private void AbrirTerminal(string pasta, string comandoInicial)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe");
                psi.Arguments = "/k " + (string.IsNullOrEmpty(comandoInicial) ? "" : comandoInicial);
                psi.WorkingDirectory = Directory.Exists(pasta) ? pasta : Casa();
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                Escrever("[erro] " + ex.Message);
            }
        }
    }

    internal static class Programa
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                string modo = args[0].ToLowerInvariant();
                if (modo == "/relatorio")
                {
                    string destino = args.Length > 1
                        ? args[1]
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "gestmypc-relatorio.txt");
                    try
                    {
                        File.WriteAllText(destino, Relatorio.Gerar(), new UTF8Encoding(false));
                        if (args.Length <= 1)
                        {
                            MessageBox.Show("Relatório escrito em:\n" + destino, "Gest My PC",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Não foi possível escrever o relatório:\n" + ex.Message, "Gest My PC",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return;
                }

                if (modo == "/desfazer")
                {
                    string mensagem;
                    Organizador.Desfazer(out mensagem);
                    if (args.Length > 1) File.WriteAllText(args[1], mensagem, new UTF8Encoding(false));
                    else MessageBox.Show(mensagem, "Gest My PC");
                    return;
                }

                if (modo == "/plano" || modo == "/organizar")
                {
                    if (args.Length < 2)
                    {
                        MessageBox.Show("Uso: gestmypc.exe " + modo + " <pasta> [saida.txt]", "Gest My PC");
                        return;
                    }
                    string pasta = args[1];
                    string saida = args.Length > 2 ? args[2] : "";
                    List<string> avisos = new List<string>();
                    List<Movimento> plano = Organizador.Planear(pasta, Organizador.CategoriasTodas(), "Organizado", true, avisos);
                    string texto;
                    if (modo == "/plano")
                    {
                        texto = Organizador.ResumoPlano(plano, pasta, "Organizado", avisos);
                    }
                    else
                    {
                        int movidos, falhas;
                        string log = Organizador.Executar(plano, out movidos, out falhas);
                        texto = "Movidos: " + movidos + Environment.NewLine + "Falhas: " + falhas + Environment.NewLine + "Registo: " + log + Environment.NewLine;
                    }
                    if (saida.Length > 0)
                    {
                        File.WriteAllText(saida, texto, new UTF8Encoding(false));
                    }
                    else
                    {
                        MessageBox.Show(texto, "Gest My PC");
                    }
                    return;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Janela());
        }
    }
}
