using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ClaudeScienceByokControl
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class CommandResult
    {
        public int ExitCode;
        public string Output;
    }

    internal sealed class GrantEntry
    {
        public string display { get; set; }
        public string source { get; set; }
        public string mount { get; set; }
        public string mode { get; set; }
        public string slug { get; set; }
    }

    internal sealed class MainForm : Form
    {
        private const string Distro = "Ubuntu";
        private const string ScienceUrl = "http://localhost:8000";
        private const string WslExitMarker = "__CLAUDE_SCIENCE_BYOK_EXIT__=";
        private const string IconFileName = "ClaudeScienceBYOK.ico";
        private const string PoweredByText = "Powered by Shiyu";
        private const string ConfigLinuxDisplay = "~/.claude-science/byok-proxy.json";

        private readonly Label statusLabel;
        private readonly Label proxyLabel;
        private readonly Label scienceLabel;
        private readonly Label upstreamLabel;
        private readonly TextBox statusBox;
        private readonly TextBox logBox;
        private readonly TextBox apiKeyBox;
        private readonly TextBox baseUrlBox;
        private readonly TextBox modelBox;
        private readonly CheckBox showKeyCheckBox;
        private readonly ThemeSwitch themeSwitch;
        private readonly RoundedButton startButton;
        private readonly RoundedButton openButton;
        private readonly RoundedButton refreshButton;
        private readonly RoundedButton stopButton;
        private readonly RoundedButton configButton;
        private readonly RoundedButton loadConfigButton;
        private readonly RoundedButton saveConfigButton;
        private readonly RoundedButton folderButton;
        private readonly PathDropDownBox grantPathBox;
        private readonly ToggleButton grantWriteToggle;
        private readonly RoundedButton grantAddButton;
        private readonly FlowLayoutPanel grantListPanel;
        private readonly Label grantHintLabel;
        private readonly StatusDot liveDot;
        private readonly StatusDot proxyDot;
        private readonly StatusDot scienceDot;
        private readonly StatusDot upstreamDot;
        private readonly Timer timer;
        private readonly List<GrantEntry> grantEntries = new List<GrantEntry>();
        private bool busy;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public MainForm()
        {
            Text = "Claude Science BYOK";
            LoadAppIcon();
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Palette.Outside;
            MinimumSize = new Size(720, 950);
            MaximumSize = new Size(720, 950);
            Size = new Size(720, 950);
            Font = UiFont(10f, FontStyle.Regular);
            DoubleBuffered = true;

            RoundedPanel root = new RoundedPanel();
            root.ThemeRole = "window";
            root.Radius = 30;
            root.FillColor = Palette.Window;
            root.BorderColor = Palette.Window;
            root.Dock = DockStyle.Fill;
            Controls.Add(root);

            Panel header = new Panel();
            header.Tag = "surface:window";
            header.BackColor = Palette.Window;
            header.Location = new Point(0, 0);
            header.Size = new Size(720, 72);
            header.MouseDown += delegate { BeginDrag(); };
            root.Controls.Add(header);

            liveDot = new StatusDot();
            liveDot.DotColor = Palette.Red;
            liveDot.Location = new Point(48, 26);
            liveDot.Size = new Size(18, 18);
            header.Controls.Add(liveDot);

            Label titleLabel = new Label();
            titleLabel.Tag = "fg:text";
            titleLabel.Text = "Claude Science BYOK";
            titleLabel.ForeColor = Palette.Text;
            titleLabel.Font = UiFont(18f, FontStyle.Bold);
            titleLabel.AutoSize = true;
            titleLabel.Location = new Point(78, 18);
            titleLabel.MouseDown += delegate { BeginDrag(); };
            header.Controls.Add(titleLabel);

            themeSwitch = new ThemeSwitch();
            themeSwitch.Location = new Point(470, 20);
            themeSwitch.Size = new Size(92, 32);
            themeSwitch.CheckedChanged += delegate
            {
                Palette.LightMode = themeSwitch.Checked;
                ApplyTheme();
            };
            header.Controls.Add(themeSwitch);

            Label minimizeLabel = new Label();
            minimizeLabel.Tag = "fg:muted";
            minimizeLabel.Text = "最小化";
            minimizeLabel.ForeColor = Palette.Muted;
            minimizeLabel.Font = UiFont(12.5f, FontStyle.Bold);
            minimizeLabel.AutoSize = true;
            minimizeLabel.Location = new Point(582, 22);
            minimizeLabel.Cursor = Cursors.Hand;
            minimizeLabel.Click += delegate { WindowState = FormWindowState.Minimized; };
            header.Controls.Add(minimizeLabel);

            Label exitLabel = new Label();
            exitLabel.Tag = "fg:muted";
            exitLabel.Text = "退出";
            exitLabel.ForeColor = Palette.Muted;
            exitLabel.Font = UiFont(12.5f, FontStyle.Bold);
            exitLabel.AutoSize = true;
            exitLabel.Location = new Point(650, 22);
            exitLabel.Cursor = Cursors.Hand;
            exitLabel.Click += delegate { Close(); };
            header.Controls.Add(exitLabel);

            RoundedPanel configPanel = new RoundedPanel();
            configPanel.ThemeRole = "plain";
            configPanel.Radius = 0;
            configPanel.FillColor = Palette.Window;
            configPanel.BorderColor = Palette.Window;
            configPanel.Location = new Point(0, 88);
            configPanel.Size = new Size(720, 334);
            root.Controls.Add(configPanel);

            Label modelCaption = SoftLabel("模型 / Model", 12f, FontStyle.Bold, Palette.Muted);
            modelCaption.Location = new Point(50, 12);
            configPanel.Controls.Add(modelCaption);
            modelBox = AddInput(configPanel, 50, 44, 622, 50, false);

            Label endpointCaption = SoftLabel("API 端点 / Base URL", 12f, FontStyle.Bold, Palette.Muted);
            endpointCaption.Location = new Point(50, 108);
            configPanel.Controls.Add(endpointCaption);
            baseUrlBox = AddInput(configPanel, 50, 140, 622, 50, false);

            Label keyCaption = SoftLabel("API Key", 12f, FontStyle.Bold, Palette.Muted);
            keyCaption.Location = new Point(50, 204);
            configPanel.Controls.Add(keyCaption);

            apiKeyBox = AddInput(configPanel, 50, 238, 506, 50, true);
            showKeyCheckBox = new ToggleButton();
            showKeyCheckBox.Tag = "showkey";
            showKeyCheckBox.Text = "显示";
            showKeyCheckBox.ForeColor = Palette.Muted;
            showKeyCheckBox.BackColor = Palette.PanelRaised;
            showKeyCheckBox.Font = UiFont(10f, FontStyle.Bold);
            showKeyCheckBox.AutoSize = false;
            showKeyCheckBox.Location = new Point(608, 202);
            showKeyCheckBox.Size = new Size(64, 30);
            showKeyCheckBox.CheckedChanged += delegate
            {
                apiKeyBox.PasswordChar = showKeyCheckBox.Checked ? '\0' : '*';
                showKeyCheckBox.Text = showKeyCheckBox.Checked ? "隐藏" : "显示";
                showKeyCheckBox.Invalidate();
            };
            configPanel.Controls.Add(showKeyCheckBox);

            saveConfigButton = new RoundedButton();
            saveConfigButton.ThemeRole = "raised";
            saveConfigButton.Text = "保存配置";
            saveConfigButton.Location = new Point(562, 236);
            saveConfigButton.Size = new Size(110, 54);
            saveConfigButton.Radius = 14;
            saveConfigButton.FillColor = Palette.PanelRaised;
            saveConfigButton.HoverColor = Palette.PanelHover;
            saveConfigButton.ForeColor = Palette.Text;
            saveConfigButton.Font = UiFont(11f, FontStyle.Bold);
            saveConfigButton.Click += async delegate { await SaveConfigFromUiAsync(); };
            configPanel.Controls.Add(saveConfigButton);
            saveConfigButton.BringToFront();

            Label configFootnote = SoftLabel("存本地  ~/.claude-science/byok-proxy.json  (0600)；密钥不会写入日志。", 10.5f, FontStyle.Bold, Palette.Muted);
            configFootnote.Location = new Point(50, 306);
            configPanel.Controls.Add(configFootnote);

            startButton = new RoundedButton();
            startButton.ThemeRole = "primary";
            startButton.Text = "一键启动并打开";
            startButton.Location = new Point(50, 448);
            startButton.Size = new Size(622, 64);
            startButton.Radius = 18;
            startButton.FillColor = Palette.Orange;
            startButton.HoverColor = Palette.OrangeHover;
            startButton.ForeColor = Color.White;
            startButton.Font = UiFont(15f, FontStyle.Bold);
            startButton.Click += async delegate { await StartByokAsync(); };
            root.Controls.Add(startButton);

            stopButton = new RoundedButton();
            stopButton.ThemeRole = "raised";
            stopButton.Text = "全部停止";
            stopButton.Location = new Point(50, 526);
            stopButton.Size = new Size(622, 54);
            stopButton.Radius = 16;
            stopButton.FillColor = Palette.PanelRaised;
            stopButton.HoverColor = Palette.PanelHover;
            stopButton.ForeColor = Palette.Text;
            stopButton.Font = UiFont(13f, FontStyle.Bold);
            stopButton.Click += async delegate { await StopByokAsync(); };
            root.Controls.Add(stopButton);

            RoundedPanel grantPanel = new RoundedPanel();
            grantPanel.ThemeRole = "window";
            grantPanel.Radius = 0;
            grantPanel.FillColor = Palette.Window;
            grantPanel.BorderColor = Palette.Line;
            grantPanel.Location = new Point(0, 594);
            grantPanel.Size = new Size(720, 176);
            root.Controls.Add(grantPanel);

            Label grantCaption = SoftLabel("文件夹授权 / Folder Access", 12f, FontStyle.Bold, Palette.Muted);
            grantCaption.Location = new Point(50, 14);
            grantPanel.Controls.Add(grantCaption);

            grantHintLabel = SoftLabel("输入 Windows 或 Linux 路径，点“读取”后会加入 Claude Science 授权。", 10f, FontStyle.Bold, Palette.Muted);
            grantHintLabel.Location = new Point(50, 42);
            grantPanel.Controls.Add(grantHintLabel);

            grantPathBox = AddComboInput(grantPanel, 50, 70, 488, 42);
            grantPathBox.KeyDown += async delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await AddGrantPathAsync();
                }
            };

            grantWriteToggle = new ToggleButton();
            grantWriteToggle.Tag = "grantwrite";
            grantWriteToggle.Text = "只读";
            grantWriteToggle.ForeColor = Palette.Muted;
            grantWriteToggle.BackColor = Palette.PanelRaised;
            grantWriteToggle.Font = UiFont(9.5f, FontStyle.Bold);
            grantWriteToggle.AutoSize = false;
            grantWriteToggle.Location = new Point(548, 70);
            grantWriteToggle.Size = new Size(58, 42);
            grantWriteToggle.CheckedChanged += delegate
            {
                grantWriteToggle.Text = grantWriteToggle.Checked ? "读写" : "只读";
                grantWriteToggle.Invalidate();
            };
            grantPanel.Controls.Add(grantWriteToggle);

            grantAddButton = new RoundedButton();
            grantAddButton.ThemeRole = "raised";
            grantAddButton.Text = "读取";
            grantAddButton.Location = new Point(612, 70);
            grantAddButton.Size = new Size(60, 42);
            grantAddButton.Radius = 12;
            grantAddButton.FillColor = Palette.PanelRaised;
            grantAddButton.HoverColor = Palette.PanelHover;
            grantAddButton.ForeColor = Palette.Text;
            grantAddButton.Font = UiFont(10f, FontStyle.Bold);
            grantAddButton.Click += async delegate { await AddGrantPathAsync(); };
            grantPanel.Controls.Add(grantAddButton);

            grantListPanel = new FlowLayoutPanel();
            grantListPanel.Tag = "surface:window";
            grantListPanel.BackColor = Palette.Window;
            grantListPanel.Location = new Point(50, 122);
            grantListPanel.Size = new Size(622, 42);
            grantListPanel.AutoScroll = true;
            grantListPanel.WrapContents = false;
            grantListPanel.FlowDirection = FlowDirection.TopDown;
            grantPanel.Controls.Add(grantListPanel);

            RoundedPanel statusPanel = new RoundedPanel();
            statusPanel.ThemeRole = "window";
            statusPanel.Radius = 0;
            statusPanel.FillColor = Palette.Window;
            statusPanel.BorderColor = Palette.Line;
            statusPanel.Location = new Point(0, 786);
            statusPanel.Size = new Size(720, 104);
            root.Controls.Add(statusPanel);

            proxyDot = AddStatus(statusPanel, 50, 28, "代理", out proxyLabel);
            scienceDot = AddStatus(statusPanel, 156, 28, "服务", out scienceLabel);
            upstreamDot = AddStatus(statusPanel, 262, 28, "上游", out upstreamLabel);

            statusLabel = SoftLabel("正在检查运行状态...", 11.5f, FontStyle.Bold, Palette.Green);
            statusLabel.Location = new Point(50, 70);
            statusPanel.Controls.Add(statusLabel);

            statusBox = new TextBox();
            statusBox.Multiline = true;
            statusBox.BorderStyle = BorderStyle.None;
            statusBox.ReadOnly = true;
            statusBox.Tag = "textbox:surface";
            statusBox.BackColor = Palette.Window;
            statusBox.ForeColor = Palette.Muted;
            statusBox.Font = UiFont(8.8f, FontStyle.Regular);
            statusBox.Location = new Point(396, 20);
            statusBox.Size = new Size(276, 68);
            statusPanel.Controls.Add(statusBox);

            logBox = new TextBox();
            logBox.Multiline = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.WordWrap = false;
            logBox.BorderStyle = BorderStyle.None;
            logBox.ReadOnly = true;
            logBox.Tag = "textbox:surface";
            logBox.BackColor = Palette.Window;
            logBox.ForeColor = Palette.Muted;
            logBox.Font = UiFont(9f, FontStyle.Regular);
            logBox.Location = new Point(0, 0);
            logBox.Size = new Size(1, 1);
            logBox.Visible = false;
            root.Controls.Add(logBox);

            Label poweredLabel = SoftLabel(PoweredByText, 10.5f, FontStyle.Bold, Palette.Muted);
            poweredLabel.Location = new Point(50, 898);
            root.Controls.Add(poweredLabel);

            openButton = FooterButton("打开面板", 50);
            openButton.Click += async delegate { await OpenScienceAsync(); };
            root.Controls.Add(openButton);

            refreshButton = FooterButton("自检", 190);
            refreshButton.Click += async delegate
            {
                await RefreshStatusAsync(true);
            };
            root.Controls.Add(refreshButton);

            loadConfigButton = FooterButton("重新读取", 336);
            loadConfigButton.Click += async delegate { await LoadConfigToUiAsync(true); };
            root.Controls.Add(loadConfigButton);

            configButton = FooterButton("配置文件", 476);
            configButton.Click += async delegate { await OpenConfigAsync(); };
            root.Controls.Add(configButton);

            folderButton = FooterButton("目录", 616);
            folderButton.Size = new Size(56, 28);
            folderButton.Click += delegate { Process.Start("explorer.exe", RepoWindows); };
            root.Controls.Add(folderButton);

            ApplyTheme();

            timer = new Timer();
            timer.Interval = 8000;
            timer.Tick += async delegate
            {
                if (!busy)
                {
                    await RefreshStatusAsync(false);
                }
            };
            timer.Start();

            Shown += async delegate
            {
                await LoadConfigToUiAsync(false);
                await LoadGrantPathsAsync(false);
                await RefreshStatusAsync(true);
            };
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            using (GraphicsPath path = RoundedRect(new Rectangle(0, 0, Width, Height), 30))
            {
                Region = new Region(path);
            }
        }

        private void ApplyTheme()
        {
            BackColor = Palette.Outside;
            ApplyThemeRecursive(this);
            Invalidate(true);
        }

        private static void ApplyThemeRecursive(Control control)
        {
            RoundedPanel panel = control as RoundedPanel;
            if (panel != null)
            {
                ApplyPanelTheme(panel);
            }

            RoundedButton button = control as RoundedButton;
            if (button != null)
            {
                ApplyButtonTheme(button);
            }

            ThemeSwitch switchControl = control as ThemeSwitch;
            if (switchControl != null)
            {
                switchControl.TrackColor = Palette.LightMode ? Palette.Panel : Palette.PanelRaised;
                switchControl.KnobColor = Palette.LightMode ? Palette.Orange : Color.FromArgb(238, 239, 244);
                switchControl.TextColor = Palette.Text;
            }

            ToggleButton toggleButton = control as ToggleButton;
            if (toggleButton != null)
            {
                toggleButton.FillColor = Palette.PanelRaised;
                toggleButton.HoverColor = Palette.PanelHover;
                toggleButton.TextColor = Palette.Text;
            }

            string tag = control.Tag as string;
            if (tag == "surface:window")
            {
                control.BackColor = Palette.Window;
            }

            Label label = control as Label;
            if (label != null)
            {
                label.ForeColor = ToneColor(tag);
                label.BackColor = Color.Transparent;
            }

            TextBox textBox = control as TextBox;
            if (textBox != null)
            {
                if (tag == "textbox:input")
                {
                    textBox.BackColor = Palette.Input;
                    textBox.ForeColor = Palette.Text;
                }
                else
                {
                    textBox.BackColor = Palette.Window;
                    textBox.ForeColor = Palette.Muted;
                }
            }

            PathDropDownBox pathDropDown = control as PathDropDownBox;
            if (pathDropDown != null)
            {
                pathDropDown.ApplyPalette();
            }

            FlowLayoutPanel flowPanel = control as FlowLayoutPanel;
            if (flowPanel != null && tag == "surface:window")
            {
                flowPanel.BackColor = Palette.Window;
            }

            CheckBox checkBox = control as CheckBox;
            if (checkBox != null && switchControl == null && toggleButton == null)
            {
                checkBox.BackColor = Palette.Window;
                checkBox.ForeColor = Palette.Muted;
            }

            foreach (Control child in control.Controls)
            {
                ApplyThemeRecursive(child);
            }

            control.Invalidate();
        }

        private static void ApplyPanelTheme(RoundedPanel panel)
        {
            if (panel.ThemeRole == "panel")
            {
                panel.FillColor = Palette.Panel;
                panel.BorderColor = Palette.Line;
            }
            else if (panel.ThemeRole == "raised")
            {
                panel.FillColor = Palette.PanelRaised;
                panel.BorderColor = Palette.PanelRaised;
            }
            else if (panel.ThemeRole == "input")
            {
                panel.FillColor = Palette.Input;
                panel.BorderColor = Palette.Input;
            }
            else if (panel.ThemeRole == "plain")
            {
                panel.FillColor = Palette.Window;
                panel.BorderColor = Palette.Window;
            }
            else
            {
                panel.FillColor = Palette.Window;
                panel.BorderColor = Palette.Line;
            }
            panel.BackColor = panel.FillColor;
            panel.UpdateRegion();
        }

        private static void ApplyButtonTheme(RoundedButton button)
        {
            if (button.ThemeRole == "primary")
            {
                button.FillColor = Palette.Orange;
                button.HoverColor = Palette.OrangeHover;
                button.ForeColor = Color.White;
            }
            else if (button.ThemeRole == "footer")
            {
                button.FillColor = Palette.Window;
                button.HoverColor = Palette.Panel;
                button.ForeColor = Palette.OrangeText;
            }
            else
            {
                button.FillColor = Palette.PanelRaised;
                button.HoverColor = Palette.PanelHover;
                button.ForeColor = Palette.Text;
            }
            button.BackColor = button.FillColor;
            button.FlatAppearance.BorderColor = button.FillColor;
            button.UpdateRegion();
        }

        private static Color ToneColor(string tag)
        {
            if (tag == "fg:text")
            {
                return Palette.Text;
            }
            if (tag == "fg:green")
            {
                return Palette.Green;
            }
            if (tag == "fg:warn")
            {
                return Palette.Warn;
            }
            if (tag == "fg:orange")
            {
                return Palette.OrangeText;
            }
            return Palette.Muted;
        }

        private void BeginDrag()
        {
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        private static string RepoWindows
        {
            get { return Application.StartupPath; }
        }

        private static string DebugLogWindows
        {
            get { return Path.Combine(Application.StartupPath, "launcher-debug.log"); }
        }

        private static string RepoLinuxPath()
        {
            return WindowsPathToWslPath(Application.StartupPath);
        }

        private static string WindowsPathToWslPath(string path)
        {
            string full = Path.GetFullPath(path).TrimEnd('\\');
            if (full.Length >= 2 && full[1] == ':')
            {
                char drive = char.ToLowerInvariant(full[0]);
                string rest = full.Substring(2).Replace('\\', '/');
                if (!rest.StartsWith("/"))
                {
                    rest = "/" + rest;
                }
                return "/mnt/" + drive + rest;
            }
            return full.Replace('\\', '/');
        }

        private static string ShellQuote(string value)
        {
            return "'" + (value ?? "").Replace("'", "'\"'\"'") + "'";
        }

        private void LoadAppIcon()
        {
            try
            {
                string iconPath = Path.Combine(Application.StartupPath, IconFileName);
                if (File.Exists(iconPath))
                {
                    Icon = new Icon(iconPath);
                    return;
                }

                Icon embeddedIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (embeddedIcon != null)
                {
                    Icon = embeddedIcon;
                }
            }
            catch
            {
            }
        }

        private static Font UiFont(float size, FontStyle style)
        {
            return new Font("Microsoft YaHei UI", size, style, GraphicsUnit.Point);
        }

        private static Font MonoFont(float size)
        {
            return new Font("Cascadia Mono", size, FontStyle.Regular, GraphicsUnit.Point);
        }

        private static Label SoftLabel(string text, float size, FontStyle style, Color color)
        {
            Label label = new Label();
            label.Tag = ToneTagForColor(color);
            label.Text = text;
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            label.Font = UiFont(size, style);
            label.AutoSize = true;
            label.UseCompatibleTextRendering = true;
            return label;
        }

        private static string ToneTagForColor(Color color)
        {
            if (color.ToArgb() == Palette.Text.ToArgb())
            {
                return "fg:text";
            }
            if (color.ToArgb() == Palette.Green.ToArgb())
            {
                return "fg:green";
            }
            if (color.ToArgb() == Palette.Warn.ToArgb())
            {
                return "fg:warn";
            }
            if (color.ToArgb() == Palette.OrangeText.ToArgb())
            {
                return "fg:orange";
            }
            return "fg:muted";
        }

        private static TextBox AddInput(Control parent, int x, int y, int width, int height, bool password)
        {
            RoundedPanel shell = new RoundedPanel();
            shell.ThemeRole = "input";
            shell.Radius = 13;
            shell.FillColor = Palette.Input;
            shell.BorderColor = Palette.Input;
            shell.Location = new Point(x, y);
            shell.Size = new Size(width, height);
            parent.Controls.Add(shell);

            TextBox box = new TextBox();
            box.Tag = "textbox:input";
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Palette.Input;
            box.ForeColor = Palette.Text;
            box.Font = UiFont(12.5f, FontStyle.Bold);
            box.Location = new Point(18, 15);
            box.Size = new Size(width - 34, 24);
            box.PasswordChar = password ? '*' : '\0';
            shell.Controls.Add(box);
            return box;
        }

        private static PathDropDownBox AddComboInput(Control parent, int x, int y, int width, int height)
        {
            RoundedPanel shell = new RoundedPanel();
            shell.ThemeRole = "input";
            shell.Radius = 13;
            shell.FillColor = Palette.Input;
            shell.BorderColor = Palette.Input;
            shell.Location = new Point(x, y);
            shell.Size = new Size(width, height);
            parent.Controls.Add(shell);

            PathDropDownBox box = new PathDropDownBox();
            box.Tag = "textbox:input";
            box.BackColor = Palette.Input;
            box.ForeColor = Palette.Text;
            box.Font = UiFont(11f, FontStyle.Bold);
            box.Location = new Point(14, 7);
            box.Size = new Size(width - 28, height - 14);
            box.ApplyPalette();
            shell.Controls.Add(box);
            return box;
        }

        private static StatusDot AddStatus(Control parent, int x, int y, string text, out Label label)
        {
            StatusDot dot = new StatusDot();
            dot.DotColor = Palette.Red;
            dot.Location = new Point(x, y);
            dot.Size = new Size(18, 18);
            parent.Controls.Add(dot);

            label = SoftLabel(text, 11f, FontStyle.Bold, Palette.Muted);
            label.Location = new Point(x + 28, y - 4);
            parent.Controls.Add(label);
            return dot;
        }

        private static RoundedButton FooterButton(string text, int x)
        {
            RoundedButton button = new RoundedButton();
            button.ThemeRole = "footer";
            button.Text = text;
            button.Location = new Point(x, 920);
            button.Size = new Size(120, 28);
            button.Radius = 8;
            button.FillColor = Palette.Window;
            button.HoverColor = Palette.Panel;
            button.ForeColor = Palette.OrangeText;
            button.Font = UiFont(10f, FontStyle.Bold);
            return button;
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private async Task<string> ReadConfigJsonAsync()
        {
            string command =
@"python3 - <<'PY'
from pathlib import Path
p = Path.home() / '.claude-science' / 'byok-proxy.json'
if p.exists():
    print(p.read_text(encoding='utf-8'), end='')
PY";
            CommandResult result = await RunWslAsync(command, 25);
            if (result.ExitCode != 0)
            {
                return "";
            }
            return result.Output ?? "";
        }

        private async Task WriteConfigJsonAsync(string json)
        {
            string payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(json ?? ""));
            string python =
                "import base64,os,sys; from pathlib import Path; " +
                "p=Path.home()/'.claude-science'/'byok-proxy.json'; " +
                "p.parent.mkdir(parents=True,exist_ok=True); " +
                "p.write_bytes(base64.b64decode(sys.stdin.buffer.read())); " +
                "os.chmod(str(p),0o600); print('saved')";
            string arguments = "-d " + Distro + " -- python3 -c " + QuoteWinArg(python);
            CommandResult result = await RunWslStandardInputAsync(arguments, payload, 25);
            if (result.ExitCode != 0)
            {
                // WSL can take longer to wake after a cold start. Retry the idempotent write once.
                result = await RunWslStandardInputAsync(arguments, payload, 25);
            }
            if (result.ExitCode != 0)
            {
                AppendDebugLog("SAVE_CONFIG exit=" + result.ExitCode + Environment.NewLine + (result.Output ?? ""));
                throw new InvalidOperationException(CleanOutput(result.Output ?? "写入配置失败"));
            }
        }

        private async Task LoadConfigToUiAsync(bool showMessage)
        {
            try
            {
                string json = await ReadConfigJsonAsync();
                if (string.IsNullOrWhiteSpace(json))
                {
                    if (showMessage)
                    {
                        MessageBox.Show("未找到配置文件：\n" + ConfigLinuxDisplay, "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    return;
                }

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Dictionary<string, object> cfg = serializer.Deserialize<Dictionary<string, object>>(json);

                apiKeyBox.Text = GetString(cfg, "api_key");
                baseUrlBox.Text = GetString(cfg, "base_url");
                modelBox.Text = GetString(cfg, "default_model");

                if (showMessage)
                {
                    AppendLog("配置已重新读取。");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("读取配置失败：\n" + ex.Message, "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string GetString(Dictionary<string, object> cfg, string key)
        {
            if (cfg == null || !cfg.ContainsKey(key) || cfg[key] == null)
            {
                return "";
            }
            return Convert.ToString(cfg[key]);
        }

        private static int GetInt(Dictionary<string, object> cfg, string key, int fallback)
        {
            if (cfg == null || !cfg.ContainsKey(key) || cfg[key] == null)
            {
                return fallback;
            }
            try
            {
                return Convert.ToInt32(cfg[key]);
            }
            catch
            {
                return fallback;
            }
        }

        private async Task SaveConfigFromUiAsync()
        {
            try
            {
                string apiKey = apiKeyBox.Text.Trim();
                string baseUrl = baseUrlBox.Text.Trim();
                string model = modelBox.Text.Trim();

                if (apiKey.Length == 0 || apiKey == "sk-xxx")
                {
                    MessageBox.Show("请填写 API Key。", "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (baseUrl.Length == 0)
                {
                    MessageBox.Show("请填写 OpenAI 兼容端点。", "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (model.Length == 0)
                {
                    MessageBox.Show("请填写模型名。", "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (baseUrl.EndsWith("/v1/chat/completions", StringComparison.OrdinalIgnoreCase))
                {
                    baseUrl = baseUrl.Substring(0, baseUrl.Length - "/v1/chat/completions".Length).TrimEnd('/');
                    baseUrlBox.Text = baseUrl;
                }

                Dictionary<string, object> existing = new Dictionary<string, object>();
                string existingJson = await ReadConfigJsonAsync();
                if (!string.IsNullOrWhiteSpace(existingJson))
                {
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    existing = serializer.Deserialize<Dictionary<string, object>>(existingJson);
                }

                string listenHost = GetString(existing, "listen_host");
                if (listenHost.Length == 0)
                {
                    listenHost = "127.0.0.1";
                }
                int listenPort = GetInt(existing, "listen_port", 8787);

                string json = BuildConfigJson(apiKey, baseUrl, listenHost, listenPort, model);
                await WriteConfigJsonAsync(json);
                AppendLog("配置已保存。API Key 不会在日志中完整显示。");

                DialogResult restart = MessageBox.Show(
                    "配置已保存。是否立即重启 BYOK 代理和 Claude Science？",
                    "Claude Science BYOK",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (restart == DialogResult.Yes)
                {
                    await StopByokAsync();
                    await StartByokAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存配置失败：\n" + ex.Message, "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string BuildConfigJson(string apiKey, string baseUrl, string listenHost, int listenPort, string model)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("{");
            builder.AppendLine("  \"api_key\": " + serializer.Serialize(apiKey) + ",");
            builder.AppendLine("  \"base_url\": " + serializer.Serialize(baseUrl) + ",");
            builder.AppendLine("  \"listen_host\": " + serializer.Serialize(listenHost) + ",");
            builder.AppendLine("  \"listen_port\": " + listenPort.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"model_map\": {");
            builder.AppendLine("    \"claude-opus-4-8\": " + serializer.Serialize(model) + ",");
            builder.AppendLine("    \"claude-sonnet-5\": " + serializer.Serialize(model) + ",");
            builder.AppendLine("    \"claude-fable-5\": " + serializer.Serialize(model));
            builder.AppendLine("  },");
            builder.AppendLine("  \"default_model\": " + serializer.Serialize(model));
            builder.AppendLine("}");
            return builder.ToString();
        }

        private static string QuoteWinArg(string value)
        {
            if (value == null)
            {
                return "\"\"";
            }
            StringBuilder builder = new StringBuilder();
            builder.Append('"');
            int backslashes = 0;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }
                if (c == '"')
                {
                    builder.Append('\\', backslashes * 2 + 1);
                    builder.Append('"');
                    backslashes = 0;
                    continue;
                }
                builder.Append('\\', backslashes);
                backslashes = 0;
                builder.Append(c);
            }
            builder.Append('\\', backslashes * 2);
            builder.Append('"');
            return builder.ToString();
        }

        private static async Task<CommandResult> RunWslAsync(string command, int timeoutSeconds)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = "wsl.exe";
            string wrappedCommand =
@"tmp=""$(mktemp)""
(
  export LANG=C.UTF-8 LC_ALL=C.UTF-8 PYTHONIOENCODING=UTF-8
" + command + @"
) >""$tmp"" 2>&1
code=$?
base64 -w0 ""$tmp""
rm -f ""$tmp""
printf '\n" + WslExitMarker + @"%s\n' ""$code""
exit 0
";
            // Python tolerates the GUI process's input encoding marker, then passes the decoded bytes to Bash.
            psi.Arguments = "-d " + Distro + " -- python3 -c " + QuoteWinArg(
                "import base64,subprocess,sys;sys.exit(subprocess.run(['bash','-s'],input=base64.b64decode(sys.stdin.buffer.read())).returncode)");
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.RedirectStandardInput = true;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            using (Process process = new Process())
            {
                process.StartInfo = psi;
                process.Start();
                byte[] scriptBytes = new UTF8Encoding(false).GetBytes(wrappedCommand);
                byte[] transportBytes = Encoding.ASCII.GetBytes(Convert.ToBase64String(scriptBytes));
                process.StandardInput.BaseStream.Write(transportBytes, 0, transportBytes.Length);
                process.StandardInput.BaseStream.Flush();
                process.StandardInput.Close();
                Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
                Task<string> stderrTask = process.StandardError.ReadToEndAsync();

                bool exited = await Task.Run(delegate { return process.WaitForExit(timeoutSeconds * 1000); });
                if (!exited)
                {
                    try { process.Kill(); } catch { }
                    return new CommandResult { ExitCode = 124, Output = "Timed out after " + timeoutSeconds + " seconds." };
                }

                string stdout = await stdoutTask;
                string stderr = await stderrTask;
                return DecodeWslOutput(stdout + stderr, process.ExitCode);
            }
        }

        private static async Task<CommandResult> RunWslStandardInputAsync(string arguments, string input, int timeoutSeconds)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = "wsl.exe";
            psi.Arguments = arguments;
            psi.RedirectStandardInput = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            using (Process process = new Process())
            {
                process.StartInfo = psi;
                process.Start();
                byte[] bytes = new UTF8Encoding(false).GetBytes(input ?? "");
                process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                process.StandardInput.BaseStream.Flush();
                process.StandardInput.Close();
                Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
                Task<string> stderrTask = process.StandardError.ReadToEndAsync();

                bool exited = await Task.Run(delegate { return process.WaitForExit(timeoutSeconds * 1000); });
                if (!exited)
                {
                    try { process.Kill(); } catch { }
                    return new CommandResult { ExitCode = 124, Output = "Timed out after " + timeoutSeconds + " seconds." };
                }

                string stdout = await stdoutTask;
                string stderr = await stderrTask;
                return new CommandResult
                {
                    ExitCode = process.ExitCode,
                    Output = CleanOutput(stdout + stderr).TrimEnd()
                };
            }
        }

        // Direct Python invocation avoids WSL's additional command-line parsing layer for status checks.
        private static Task<CommandResult> RunWslPythonAsync(string pythonProgram, int timeoutSeconds)
        {
            string arguments = "-d " + Distro + " -- python3 -c " + QuoteWinArg(pythonProgram);
            return RunWslStandardInputAsync(arguments, "", timeoutSeconds);
        }

        private static CommandResult DecodeWslOutput(string text, int fallbackExitCode)
        {
            if (text == null)
            {
                return new CommandResult { ExitCode = fallbackExitCode, Output = "" };
            }

            int markerIndex = text.LastIndexOf(WslExitMarker, StringComparison.Ordinal);
            if (markerIndex < 0)
            {
                return new CommandResult { ExitCode = fallbackExitCode, Output = CleanOutput(text).TrimEnd() };
            }

            string encoded = Regex.Replace(text.Substring(0, markerIndex), @"\s+", "");
            string exitText = text.Substring(markerIndex + WslExitMarker.Length).Trim();
            int lineBreak = exitText.IndexOfAny(new[] { '\r', '\n' });
            if (lineBreak >= 0)
            {
                exitText = exitText.Substring(0, lineBreak).Trim();
            }

            int exitCode = fallbackExitCode;
            int parsedExit;
            if (int.TryParse(exitText, out parsedExit))
            {
                exitCode = parsedExit;
            }

            try
            {
                byte[] bytes = Convert.FromBase64String(encoded);
                return new CommandResult
                {
                    ExitCode = exitCode,
                    Output = CleanOutput(Encoding.UTF8.GetString(bytes)).TrimEnd()
                };
            }
            catch
            {
                return new CommandResult { ExitCode = exitCode, Output = CleanOutput(text).TrimEnd() };
            }
        }

        private static string CleanOutput(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }

            text = Regex.Replace(text, @"\x1B\[[0-?]*[ -/]*[@-~]", "");
            StringBuilder builder = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n' || c == '\t' || !char.IsControl(c))
                {
                    builder.Append(c);
                }
            }
            return RepairMojibake(builder.ToString());
        }

        private static string RepairMojibake(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }

            string best = text;
            int bestScore = TextQualityScore(text);
            int[] codePages = new[] { 1252, 28591, 936, 54936 };
            for (int i = 0; i < codePages.Length; i++)
            {
                try
                {
                    Encoding sourceEncoding = Encoding.GetEncoding(codePages[i]);
                    string candidate = Encoding.UTF8.GetString(sourceEncoding.GetBytes(text));
                    int score = TextQualityScore(candidate);
                    if (score > bestScore + 6)
                    {
                        best = candidate;
                        bestScore = score;
                    }
                }
                catch
                {
                }
            }
            return best;
        }

        private static int TextQualityScore(string text)
        {
            int score = 0;
            string[] goodWords = new[]
            {
                "代理", "上游", "密钥", "模型", "映射", "健康", "检查", "启动", "退出", "日志",
                "运行", "服务", "正在", "已打开", "失败", "停止", "端点"
            };
            for (int i = 0; i < goodWords.Length; i++)
            {
                if (text.Contains(goodWords[i]))
                {
                    score += 8;
                }
            }

            string[] badWords = new[] { "Ã", "Â", "â", "ä", "å", "ç", "浠", "涓", "悊", "鏃", "锛", "鈥", "�" };
            for (int i = 0; i < badWords.Length; i++)
            {
                if (text.Contains(badWords[i]))
                {
                    score -= 5;
                }
            }
            return score;
        }

        private static string MaskSecrets(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            return Regex.Replace(text, @"sk-[A-Za-z0-9_\-]{8,}", delegate(Match match)
            {
                string value = match.Value;
                return value.Substring(0, Math.Min(7, value.Length)) + "...";
            });
        }

        private static void AppendDebugLog(string text)
        {
            try
            {
                File.AppendAllText(
                    DebugLogWindows,
                    "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + MaskSecrets(CleanOutput(text)) + Environment.NewLine + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        private void SetBusy(bool value)
        {
            busy = value;
            Cursor = value ? Cursors.WaitCursor : Cursors.Default;
            startButton.Enabled = !value;
            openButton.Enabled = !value;
            refreshButton.Enabled = !value;
            stopButton.Enabled = !value;
            configButton.Enabled = !value;
            loadConfigButton.Enabled = !value;
            saveConfigButton.Enabled = !value;
            folderButton.Enabled = !value;
            grantPathBox.Enabled = !value;
            grantWriteToggle.Enabled = !value;
            grantAddButton.Enabled = !value;
            grantListPanel.Enabled = !value;
            Application.DoEvents();
        }

        private void SetOperationText(string startText, string stopText)
        {
            startButton.Text = startText;
            stopButton.Text = stopText;
            startButton.Invalidate();
            stopButton.Invalidate();
        }

        private void AppendLog(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }
            logBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + MaskSecrets(CleanOutput(text)) + Environment.NewLine);
            logBox.SelectionStart = logBox.TextLength;
            logBox.ScrollToCaret();
        }

        private async Task StartByokAsync()
        {
            SetBusy(true);
            SetOperationText("启动中...", "请稍候");
            try
            {
                AppendLog("已提交启动命令，正在后台启动 Claude Science BYOK...");
                CommandResult result = await StartWslServicesAsync();
                AppendLog(result.Output);
                AppendDebugLog("START exit=" + result.ExitCode + Environment.NewLine + result.Output);

                bool running = await WaitForStatusAsync(true, 24, 1000);
                if (!running)
                {
                    CommandResult startLog = await RunWslAsync("tail -n 80 \"$HOME/.claude-science/byok-launcher-start.log\" 2>/dev/null || true", 5);
                    AppendLog(startLog.Output);
                    AppendDebugLog("START_LOG" + Environment.NewLine + startLog.Output);
                    MessageBox.Show("启动失败。日志已写入：\n" + DebugLogWindows, "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else
                {
                    if (result.ExitCode != 0)
                    {
                        AppendLog("启动命令返回非 0，但代理和服务已经运行，已按成功处理。");
                    }
                    try
                    {
                        await OpenScienceUrlAsync();
                    }
                    catch (Exception ex)
                    {
                        AppendLog("面板自动打开失败：" + ex.Message);
                    }
                }
            }
            finally
            {
                SetOperationText("一键启动并打开", "全部停止");
                SetBusy(false);
            }
        }

        private async Task<CommandResult> StartWslServicesAsync()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string repoPathJson = serializer.Serialize(RepoLinuxPath());
            string python =
                "import os,subprocess; from pathlib import Path; " +
                "root=Path(" + repoPathJson + "); " +
                "data=Path.home()/'.claude-science'; data.mkdir(parents=True,exist_ok=True); " +
                "log=open(str(data/'byok-launcher-start.log'),'ab',0); " +
                "subprocess.Popen(['bash',str(root/'start-wsl.sh')],stdin=subprocess.DEVNULL,stdout=log,stderr=subprocess.STDOUT,start_new_session=True); " +
                "print('启动命令已进入后台。')";
            return await RunWslPythonAsync(python, 8);
        }

        private async Task StopByokAsync()
        {
            SetBusy(true);
            SetOperationText("请稍候", "停止中...");
            try
            {
                AppendLog("正在快速停止 Claude Science 和 BYOK 代理...");
                string proxyScriptPath = ShellQuote(RepoLinuxPath() + "/proxy.py");
                string command =
@"science_pid=""$(timeout 2s claude-science status 2>/dev/null | python3 -c 'import json,sys
try:
    data=json.load(sys.stdin)
    print(data.get(""pid"") or """")
except Exception:
    pass' 2>/dev/null || true)""
if [ -n ""$science_pid"" ] && kill -0 ""$science_pid"" 2>/dev/null; then
  kill ""$science_pid"" 2>/dev/null || true
fi
timeout 2s claude-science stop >/dev/null 2>&1 || true
if [ -s ""$HOME/.claude-science/byok-proxy.pid"" ]; then
  pid=""$(cat ""$HOME/.claude-science/byok-proxy.pid"" 2>/dev/null || true)""
  if [ -n ""$pid"" ] && kill -0 ""$pid"" 2>/dev/null; then
    kill ""$pid"" 2>/dev/null || true
  fi
  rm -f ""$HOME/.claude-science/byok-proxy.pid""
fi
port=""8787""
if [ -f ""$HOME/.claude-science/byok-proxy.json"" ]; then
  parsed_port=""$(grep -o '""listen_port""[[:space:]]*:[[:space:]]*[0-9]*' ""$HOME/.claude-science/byok-proxy.json"" 2>/dev/null | grep -o '[0-9]*$' | head -n 1 || true)""
  if [ -n ""$parsed_port"" ]; then
    port=""$parsed_port""
  fi
fi
listener_pid=""$(ss -ltnp ""sport = :$port"" 2>/dev/null | sed -n 's/.*pid=\([0-9][0-9]*\).*/\1/p' | head -n 1)""
if [ -n ""$listener_pid"" ] && kill -0 ""$listener_pid"" 2>/dev/null; then
  kill ""$listener_pid"" 2>/dev/null || true
fi
pkill -f " + proxyScriptPath + @" 2>/dev/null || true
sleep 0.4
for pid in ""$science_pid"" ""$listener_pid""; do
  if [ -n ""$pid"" ] && kill -0 ""$pid"" 2>/dev/null; then
    kill -9 ""$pid"" 2>/dev/null || true
  fi
done
printf 'Stopped.\n'";
                CommandResult result = await RunWslAsync(command, 8);
                AppendLog(result.Output);
                await WaitForStatusAsync(false, 8, 500);
            }
            finally
            {
                SetOperationText("一键启动并打开", "全部停止");
                SetBusy(false);
            }
        }

        private async Task<bool> WaitForStatusAsync(bool expectedRunning, int attempts, int delayMs)
        {
            bool running = false;
            for (int i = 0; i < attempts; i++)
            {
                running = await RefreshStatusAsync(i == attempts - 1);
                if (running == expectedRunning)
                {
                    return running;
                }

                if (expectedRunning)
                {
                    statusLabel.Text = "正在启动... " + (i + 1).ToString() + "/" + attempts.ToString();
                    statusLabel.Tag = "fg:warn";
                    statusLabel.ForeColor = Palette.Warn;
                }
                else
                {
                    statusLabel.Text = "正在停止... " + (i + 1).ToString() + "/" + attempts.ToString();
                    statusLabel.Tag = "fg:warn";
                    statusLabel.ForeColor = Palette.Warn;
                }
                await Task.Delay(delayMs);
            }
            return running;
        }

        private async Task OpenScienceAsync()
        {
            SetBusy(true);
            try
            {
                await OpenScienceUrlAsync();
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async Task OpenScienceUrlAsync()
        {
            string python =
@"import subprocess
from pathlib import Path
executable=str(Path.home()/'.local'/'bin'/'claude-science')
raw=subprocess.check_output([executable,'url'],stderr=subprocess.DEVNULL,timeout=5).decode('utf-8','replace')
for line in reversed(raw.splitlines()):
    line=line.strip()
    if line.startswith(('http://','https://')):
        print(line)
        break
";
            CommandResult result = await RunWslPythonAsync(python, 8);
            string url = FirstHttpLine(result.Output);
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new InvalidOperationException("未能获取 Claude Science 的本机授权链接。请先点击“一键启动并打开”后重试。");
            }
            Process.Start(url);
            AppendLog("已打开 Claude Science 面板。");
        }

        private static string FirstHttpLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }
            string[] lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    return line;
                }
            }
            return null;
        }

        private async Task<bool> RefreshStatusAsync(bool includeDetails)
        {
            string command =
@"proxy_json=""$(curl --max-time 1 -fsS http://127.0.0.1:8787/health 2>/dev/null || true)""
science_json=""$(timeout 2s claude-science status 2>/dev/null || true)""
proxy_pid=""""
if [ -s ""$HOME/.claude-science/byok-proxy.pid"" ]; then
  proxy_pid=""$(cat ""$HOME/.claude-science/byok-proxy.pid"" 2>/dev/null || true)""
fi
printf 'PROXY_PID=%s\n' ""$proxy_pid""
printf 'PROXY_HEALTH=%s\n' ""$proxy_json""
printf 'SCIENCE_STATUS=%s\n' ""$science_json""";
            CommandResult result = await ReadWslServiceStatusAsync();
            string text = result.Output ?? "";
            bool proxyOk = text.Contains("\"proxy_ok\":true");
            bool scienceOk = text.Contains("\"science_ok\":true");
            bool upstreamOk = text.Contains("\"upstream_ok\":true");

            liveDot.DotColor = scienceOk ? Palette.Green : Palette.Red;
            proxyDot.DotColor = proxyOk ? Palette.Green : Palette.Red;
            scienceDot.DotColor = scienceOk ? Palette.Green : Palette.Red;
            upstreamDot.DotColor = upstreamOk ? Palette.Green : Palette.Red;
            liveDot.Invalidate();
            proxyDot.Invalidate();
            scienceDot.Invalidate();
            upstreamDot.Invalidate();

            proxyLabel.Tag = proxyOk ? "fg:text" : "fg:muted";
            scienceLabel.Tag = scienceOk ? "fg:text" : "fg:muted";
            upstreamLabel.Tag = upstreamOk ? "fg:text" : "fg:muted";
            proxyLabel.ForeColor = proxyOk ? Palette.Text : Palette.Muted;
            scienceLabel.ForeColor = scienceOk ? Palette.Text : Palette.Muted;
            upstreamLabel.ForeColor = upstreamOk ? Palette.Text : Palette.Muted;

            if (proxyOk && scienceOk)
            {
                statusLabel.Text = "运行中。已连接 BYOK 代理，可以在浏览器面板使用。";
                statusLabel.Tag = "fg:green";
                statusLabel.ForeColor = Palette.Green;
            }
            else if (proxyOk || scienceOk)
            {
                statusLabel.Text = "部分组件运行中。建议点击“一键启动并打开”。";
                statusLabel.Tag = "fg:warn";
                statusLabel.ForeColor = Palette.Warn;
            }
            else
            {
                statusLabel.Text = "未运行。点击“一键启动并打开”。";
                statusLabel.Tag = "fg:warn";
                statusLabel.ForeColor = Palette.Warn;
            }

            statusBox.Text = BuildStatusSummary(proxyOk, scienceOk, upstreamOk);
            return proxyOk && scienceOk;
        }

        private static async Task<CommandResult> ReadWslServiceStatusAsync()
        {
            string python =
@"import json,subprocess,urllib.request
from pathlib import Path
status={'proxy_ok':False,'science_ok':False,'upstream_ok':False}
try:
    config_path=Path.home()/'.claude-science'/'byok-proxy.json'
    config=json.loads(config_path.read_text(encoding='utf-8')) if config_path.exists() else {}
    host=str(config.get('listen_host') or '127.0.0.1')
    port=int(config.get('listen_port') or 8787)
    with urllib.request.urlopen('http://%s:%s/health' % (host,port),timeout=1) as response:
        health=json.loads(response.read().decode('utf-8'))
    status['proxy_ok']=health.get('status') == 'ok'
    status['upstream_ok']=status['proxy_ok'] and bool(health.get('upstream'))
except Exception:
    pass
try:
    executable=str(Path.home()/'.local'/'bin'/'claude-science')
    raw=subprocess.check_output([executable,'status'],stderr=subprocess.DEVNULL,timeout=2)
    status['science_ok']=bool(json.loads(raw.decode('utf-8')).get('running'))
except Exception:
    pass
print(json.dumps(status,separators=(',',':')))
";
            return await RunWslPythonAsync(python, 5);
        }

        private static string BuildStatusSummary(bool proxyOk, bool scienceOk, bool upstreamOk)
        {
            return
                "代理：" + (proxyOk ? "运行" : "停止") + Environment.NewLine +
                "服务：" + (scienceOk ? "运行" : "停止") + Environment.NewLine +
                "上游：" + (upstreamOk ? "已连接" : "未连接");
        }

        private async Task LoadGrantPathsAsync(bool showMessage)
        {
            try
            {
                string command =
@"python3 - <<'PY'
import json
from pathlib import Path
data_dir = Path.home() / '.claude-science'
grants_file = data_dir / 'byok-launcher-grants.json'
entries = []
if grants_file.exists():
    try:
        loaded = json.loads(grants_file.read_text(encoding='utf-8'))
        if isinstance(loaded, list):
            entries = loaded
    except Exception:
        entries = []
print(json.dumps(entries, ensure_ascii=False))
PY";
                CommandResult result = await RunWslAsync(command, 8);
                if (result.ExitCode != 0)
                {
                    throw new InvalidOperationException(result.Output);
                }
                ApplyGrantEntries(result.Output);
                if (showMessage)
                {
                    AppendLog("授权路径列表已刷新。");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("读取授权路径失败：\n" + ex.Message, "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ApplyGrantEntries(string json)
        {
            grantEntries.Clear();
            if (!string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    List<GrantEntry> entries = serializer.Deserialize<List<GrantEntry>>(json);
                    if (entries != null)
                    {
                        for (int i = 0; i < entries.Count; i++)
                        {
                            GrantEntry entry = entries[i];
                            if (entry != null && !string.IsNullOrWhiteSpace(entry.display) && !string.IsNullOrWhiteSpace(entry.mount))
                            {
                                grantEntries.Add(entry);
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            grantPathBox.Items.Clear();
            for (int i = 0; i < grantEntries.Count; i++)
            {
                grantPathBox.Items.Add(grantEntries[i].display);
            }
            RenderGrantRows();
        }

        private void RenderGrantRows()
        {
            grantListPanel.Controls.Clear();
            if (grantEntries.Count == 0)
            {
                Label empty = SoftLabel("还没有添加路径。", 10f, FontStyle.Bold, Palette.Muted);
                empty.Size = new Size(590, 28);
                empty.AutoSize = false;
                grantListPanel.Controls.Add(empty);
                return;
            }

            for (int i = 0; i < grantEntries.Count; i++)
            {
                grantListPanel.Controls.Add(BuildGrantRow(grantEntries[i]));
            }
        }

        private Control BuildGrantRow(GrantEntry entry)
        {
            RoundedPanel row = new RoundedPanel();
            row.ThemeRole = "raised";
            row.Radius = 10;
            row.FillColor = Palette.PanelRaised;
            row.BorderColor = Palette.PanelRaised;
            row.Size = new Size(604, 30);
            row.Margin = new Padding(0, 0, 0, 8);

            Label mode = SoftLabel((entry.mode == "rw" ? "读写" : "只读"), 9f, FontStyle.Bold, entry.mode == "rw" ? Palette.OrangeText : Palette.Muted);
            mode.AutoSize = false;
            mode.TextAlign = ContentAlignment.MiddleLeft;
            mode.Location = new Point(12, 5);
            mode.Size = new Size(46, 20);
            row.Controls.Add(mode);

            Label path = SoftLabel(entry.display, 9.5f, FontStyle.Bold, Palette.Text);
            path.AutoSize = false;
            path.Location = new Point(64, 5);
            path.Size = new Size(488, 20);
            path.TextAlign = ContentAlignment.MiddleLeft;
            path.UseCompatibleTextRendering = false;
            row.Controls.Add(path);

            Label remove = SoftLabel("×", 13f, FontStyle.Bold, Palette.Red);
            remove.AutoSize = false;
            remove.TextAlign = ContentAlignment.MiddleCenter;
            remove.Location = new Point(562, 3);
            remove.Size = new Size(28, 24);
            remove.Cursor = Cursors.Hand;
            remove.Click += async delegate { await RemoveGrantPathAsync(entry); };
            row.Controls.Add(remove);

            return row;
        }

        private async Task AddGrantPathAsync()
        {
            string input = (grantPathBox.Text ?? "").Trim();
            string display;
            string source;
            string error;
            if (!TryNormalizeGrantPath(input, out display, out source, out error))
            {
                MessageBox.Show(error, "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string mode = grantWriteToggle.Checked ? "rw" : "ro";
            string slug = BuildGrantSlug(display);
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["display"] = display;
            payload["source"] = source;
            payload["slug"] = slug;
            payload["mode"] = mode;

            SetBusy(true);
            try
            {
                CommandResult result = await RunWslAsync(BuildAddGrantCommand(payload), 20);
                if (result.ExitCode != 0)
                {
                    MessageBox.Show("添加授权路径失败：\n" + result.Output, "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                ApplyGrantEntries(result.Output);
                grantPathBox.Text = display;
                grantHintLabel.Text = "已添加。Claude Science 可使用 ~/ClaudeScienceAccess/" + slug;
                AppendLog("已添加授权路径：" + display);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async Task RemoveGrantPathAsync(GrantEntry entry)
        {
            if (entry == null)
            {
                return;
            }
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["mount"] = entry.mount ?? "";
            payload["source"] = entry.source ?? "";
            payload["slug"] = entry.slug ?? "";

            SetBusy(true);
            try
            {
                CommandResult result = await RunWslAsync(BuildRemoveGrantCommand(payload), 20);
                if (result.ExitCode != 0)
                {
                    MessageBox.Show("移除授权路径失败：\n" + result.Output, "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                ApplyGrantEntries(result.Output);
                grantHintLabel.Text = "已移除路径授权。";
                AppendLog("已移除授权路径：" + entry.display);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private static string BuildAddGrantCommand(Dictionary<string, object> payload)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(serializer.Serialize(payload)));
            return
@"python3 - <<'PY'
import base64, json, sqlite3, subprocess, sys, time, uuid
from pathlib import Path

payload = json.loads(base64.b64decode('" + encoded + @"').decode('utf-8'))
data_dir = Path.home() / '.claude-science'
grants_file = data_dir / 'byok-launcher-grants.json'
access_root = Path.home() / 'ClaudeScienceAccess'
source = Path(payload['source'])
slug = payload['slug']
mode = 'rw' if payload.get('mode') == 'rw' else 'ro'
mount = access_root / slug

if not source.exists() or not source.is_dir():
    print('Path does not exist or is not a directory: ' + str(source))
    sys.exit(2)

data_dir.mkdir(parents=True, exist_ok=True)
access_root.mkdir(parents=True, exist_ok=True)
mount.mkdir(parents=True, exist_ok=True)

if subprocess.run(['mountpoint', '-q', str(mount)]).returncode == 0:
    subprocess.run(['sudo', '-n', 'umount', str(mount)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
subprocess.check_call(['sudo', '-n', 'mount', '--bind', str(source), str(mount)])
if mode == 'ro':
    subprocess.check_call(['sudo', '-n', 'mount', '-o', 'remount,bind,ro', str(mount)])

db = data_dir / 'operon-cli.db'
if db.exists():
    try:
        con = sqlite3.connect(str(db), timeout=10)
        con.execute('delete from host_grants where host_path=? or mount_name=?', (str(mount), slug))
        con.execute(
            'insert into host_grants(id,user_id,host_path,mount_name,created_at,mode) values(?,?,?,?,?,?)',
            (str(uuid.uuid4()), 'local-dev', str(mount), slug, int(time.time() * 1000), mode),
        )
        con.commit()
        con.close()
    except Exception:
        pass

entries = []
if grants_file.exists():
    try:
        loaded = json.loads(grants_file.read_text(encoding='utf-8'))
        if isinstance(loaded, list):
            entries = loaded
    except Exception:
        entries = []
entries = [e for e in entries if e.get('source') != str(source) and e.get('mount') != str(mount)]
entries.insert(0, {
    'display': payload['display'],
    'source': str(source),
    'mount': str(mount),
    'mode': mode,
    'slug': slug,
})
grants_file.write_text(json.dumps(entries, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(entries, ensure_ascii=False))
PY";
        }

        private static string BuildRemoveGrantCommand(Dictionary<string, object> payload)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(serializer.Serialize(payload)));
            return
@"python3 - <<'PY'
import base64, json, sqlite3, subprocess
from pathlib import Path

payload = json.loads(base64.b64decode('" + encoded + @"').decode('utf-8'))
data_dir = Path.home() / '.claude-science'
grants_file = data_dir / 'byok-launcher-grants.json'
mount = Path(payload.get('mount') or '')
source = payload.get('source') or ''
slug = payload.get('slug') or ''

if str(mount):
    if subprocess.run(['mountpoint', '-q', str(mount)]).returncode == 0:
        if subprocess.run(['sudo', '-n', 'umount', str(mount)]).returncode != 0:
            subprocess.run(['sudo', '-n', 'umount', '-l', str(mount)])
    try:
        mount.rmdir()
    except Exception:
        pass

db = data_dir / 'operon-cli.db'
if db.exists():
    try:
        con = sqlite3.connect(str(db), timeout=10)
        con.execute('delete from host_grants where host_path=? or mount_name=?', (str(mount), slug))
        con.commit()
        con.close()
    except Exception:
        pass

entries = []
if grants_file.exists():
    try:
        loaded = json.loads(grants_file.read_text(encoding='utf-8'))
        if isinstance(loaded, list):
            entries = loaded
    except Exception:
        entries = []
entries = [e for e in entries if e.get('mount') != str(mount) and e.get('source') != source and e.get('slug') != slug]
grants_file.write_text(json.dumps(entries, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(entries, ensure_ascii=False))
PY";
        }

        private static bool TryNormalizeGrantPath(string input, out string display, out string source, out string error)
        {
            display = "";
            source = "";
            error = "";
            input = TrimQuotes(input);
            if (string.IsNullOrWhiteSpace(input))
            {
                error = "请先填写一个文件夹路径。";
                return false;
            }

            if (input.StartsWith("/", StringComparison.Ordinal))
            {
                display = input.TrimEnd('/');
                source = display;
                return true;
            }

            string wslPrefix = @"\\wsl.localhost\Ubuntu\";
            string wslPrefixOld = @"\\wsl$\Ubuntu\";
            if (input.StartsWith(wslPrefix, StringComparison.OrdinalIgnoreCase))
            {
                source = "/" + input.Substring(wslPrefix.Length).Replace('\\', '/').TrimStart('/');
                display = source;
                return true;
            }
            if (input.StartsWith(wslPrefixOld, StringComparison.OrdinalIgnoreCase))
            {
                source = "/" + input.Substring(wslPrefixOld.Length).Replace('\\', '/').TrimStart('/');
                display = source;
                return true;
            }

            try
            {
                string windowsPath = input;
                if (File.Exists(windowsPath))
                {
                    windowsPath = Path.GetDirectoryName(Path.GetFullPath(windowsPath));
                }
                else if (!Directory.Exists(windowsPath))
                {
                    error = "Windows 中找不到这个文件夹：\n" + input;
                    return false;
                }
                windowsPath = Path.GetFullPath(windowsPath).TrimEnd('\\');
                display = windowsPath;
                source = WindowsPathToWslPath(windowsPath);
                return true;
            }
            catch (Exception ex)
            {
                error = "路径格式不正确：\n" + ex.Message;
                return false;
            }
        }

        private static string TrimQuotes(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length >= 2)
            {
                char first = text[0];
                char last = text[text.Length - 1];
                if ((first == '"' && last == '"') || (first == '\'' && last == '\''))
                {
                    return text.Substring(1, text.Length - 2).Trim();
                }
            }
            return text;
        }

        private static string BuildGrantSlug(string path)
        {
            string normalized = (path ?? "folder").Replace('\\', '/').TrimEnd('/');
            int index = normalized.LastIndexOf('/');
            string name = index >= 0 ? normalized.Substring(index + 1) : normalized;
            name = Regex.Replace(name, @"[^A-Za-z0-9._-]+", "-").Trim('-', '.');
            if (name.Length == 0)
            {
                name = "folder";
            }
            if (name.Length > 30)
            {
                name = name.Substring(0, 30).Trim('-', '.');
            }
            return name + "-" + ShortHash(normalized.ToLowerInvariant()).Substring(0, 8);
        }

        private static string ShortHash(string text)
        {
            using (SHA1 sha1 = SHA1.Create())
            {
                byte[] hash = sha1.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""));
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < hash.Length; i++)
                {
                    builder.Append(hash[i].ToString("x2"));
                }
                return builder.ToString();
            }
        }

        private async Task RefreshLogsAsync()
        {
            string command =
@"clean_tail() {
  if [ -f ""$1"" ]; then
    tail -n 120 ""$1"" | iconv -f UTF-8 -t UTF-8 -c 2>/dev/null || tail -n 120 ""$1""
  else
    printf '%s\n' ""$2""
  fi
}
printf '=== BYOK proxy log ===\n'
clean_tail ""$HOME/.claude-science/byok-proxy.log"" 'No BYOK proxy log yet.'
printf '\n=== Claude Science server log ===\n'
latest=""$(ls -t ""$HOME/.claude-science/logs""/server-*.log 2>/dev/null | head -n 1)""
if [ -n ""$latest"" ]; then
  printf '%s\n' ""$latest""
  clean_tail ""$latest"" 'No Claude Science server log yet.'
else
  printf 'No Claude Science server log yet.\n'
fi";
            CommandResult result = await RunWslAsync(command, 20);
            logBox.Text = MaskSecrets(CleanOutput(result.Output ?? "")) + Environment.NewLine;
            logBox.SelectionStart = logBox.TextLength;
            logBox.ScrollToCaret();
        }

        private async Task OpenConfigAsync()
        {
            string command =
@"p=""$HOME/.claude-science/byok-proxy.json""
if [ -f ""$p"" ]; then
  wslpath -w ""$p""
fi";
            CommandResult result = await RunWslAsync(command, 8);
            string path = FirstNonEmptyLine(result.Output);
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                Process.Start("notepad.exe", path);
                return;
            }
            MessageBox.Show("未找到配置文件：\n" + ConfigLinuxDisplay, "Claude Science BYOK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string FirstNonEmptyLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }
            string[] lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length > 0)
                {
                    return line;
                }
            }
            return null;
        }
    }

    internal static class Palette
    {
        public static bool LightMode;

        public static Color Outside
        {
            get { return LightMode ? Color.FromArgb(214, 216, 222) : Color.Black; }
        }

        public static Color Window
        {
            get { return LightMode ? Color.FromArgb(246, 247, 250) : Color.FromArgb(35, 36, 41); }
        }

        public static Color Panel
        {
            get { return LightMode ? Color.FromArgb(235, 237, 244) : Color.FromArgb(47, 45, 57); }
        }

        public static Color PanelRaised
        {
            get { return LightMode ? Color.FromArgb(255, 255, 255) : Color.FromArgb(38, 39, 45); }
        }

        public static Color PanelHover
        {
            get { return LightMode ? Color.FromArgb(226, 229, 238) : Color.FromArgb(55, 54, 64); }
        }

        public static Color Input
        {
            get { return LightMode ? Color.FromArgb(232, 235, 244) : Color.FromArgb(47, 46, 58); }
        }

        public static Color Line
        {
            get { return LightMode ? Color.FromArgb(218, 221, 232) : Color.FromArgb(50, 51, 58); }
        }

        public static Color Text
        {
            get { return LightMode ? Color.FromArgb(31, 34, 42) : Color.FromArgb(246, 246, 248); }
        }

        public static Color Muted
        {
            get { return LightMode ? Color.FromArgb(100, 105, 118) : Color.FromArgb(166, 166, 176); }
        }

        public static Color Green
        {
            get { return Color.FromArgb(44, 205, 130); }
        }

        public static Color Red
        {
            get { return Color.FromArgb(225, 74, 86); }
        }

        public static Color Warn
        {
            get { return Color.FromArgb(213, 121, 82); }
        }

        public static Color Orange
        {
            get { return Color.FromArgb(205, 88, 46); }
        }

        public static Color OrangeHover
        {
            get { return Color.FromArgb(223, 101, 53); }
        }

        public static Color OrangeText
        {
            get { return LightMode ? Color.FromArgb(183, 79, 49) : Color.FromArgb(222, 113, 82); }
        }
    }

    internal sealed class RoundedPanel : Panel
    {
        public string ThemeRole = "window";
        public int Radius = 12;
        public Color FillColor = Color.FromArgb(35, 36, 41);
        public Color BorderColor = Color.FromArgb(50, 51, 58);

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRegion();
        }

        public void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }
            using (GraphicsPath path = CreatePath(new Rectangle(0, 0, Width, Height), Radius))
            {
                Region = new Region(path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = CreatePath(rect, Radius))
            using (SolidBrush brush = new SolidBrush(FillColor))
            using (Pen pen = new Pen(BorderColor))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }

        private static GraphicsPath CreatePath(Rectangle bounds, int radius)
        {
            if (radius <= 0)
            {
                GraphicsPath plain = new GraphicsPath();
                plain.AddRectangle(bounds);
                return plain;
            }
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class RoundedButton : Button
    {
        public string ThemeRole = "raised";
        public int Radius = 12;
        public Color FillColor = Palette.PanelRaised;
        public Color HoverColor = Palette.PanelHover;
        private bool hover;

        public RoundedButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            FlatAppearance.MouseDownBackColor = Color.Transparent;
            FlatAppearance.MouseOverBackColor = Color.Transparent;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRegion();
        }

        public void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }
            using (GraphicsPath path = CreatePath(new Rectangle(0, 0, Width, Height), Radius))
            {
                Region = new Region(path);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color background = Parent == null ? Palette.Window : Parent.BackColor;
            e.Graphics.Clear(background);
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = CreatePath(rect, Radius))
            using (SolidBrush brush = new SolidBrush(hover ? HoverColor : FillColor))
            {
                e.Graphics.FillPath(brush, path);
            }

            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                rect,
                ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private static GraphicsPath CreatePath(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class ToggleButton : CheckBox
    {
        public int Radius = 10;
        public Color FillColor = Palette.PanelRaised;
        public Color HoverColor = Palette.PanelHover;
        public Color TextColor = Palette.Text;
        private bool hover;

        public ToggleButton()
        {
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            FlatAppearance.MouseDownBackColor = Color.Transparent;
            FlatAppearance.MouseOverBackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
            TextAlign = ContentAlignment.MiddleCenter;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }
            using (GraphicsPath path = CreatePath(new Rectangle(0, 0, Width, Height), Radius))
            {
                Region = new Region(path);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color background = Parent == null ? Palette.Window : Parent.BackColor;
            e.Graphics.Clear(background);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = CreatePath(rect, Radius))
            using (SolidBrush brush = new SolidBrush(hover || Checked ? HoverColor : FillColor))
            {
                e.Graphics.FillPath(brush, path);
            }

            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                rect,
                TextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private static GraphicsPath CreatePath(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class PathDropDownBox : Control
    {
        private readonly TextBox textBox;
        private readonly DropArrowButton arrowButton;
        private readonly ContextMenuStrip menu;

        public readonly List<string> Items = new List<string>();

        public override string Text
        {
            get { return textBox == null ? base.Text : textBox.Text; }
            set
            {
                if (textBox == null)
                {
                    base.Text = value ?? "";
                    return;
                }
                textBox.Text = value ?? "";
            }
        }

        public PathDropDownBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            textBox = new TextBox();
            textBox.Tag = "textbox:input";
            textBox.BorderStyle = BorderStyle.None;
            textBox.Location = new Point(0, 7);
            textBox.Font = Font;
            textBox.KeyDown += delegate(object sender, KeyEventArgs e) { OnKeyDown(e); };
            Controls.Add(textBox);

            arrowButton = new DropArrowButton();
            arrowButton.Cursor = Cursors.Hand;
            arrowButton.Click += delegate { ShowPathMenu(); };
            Controls.Add(arrowButton);

            menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;
            menu.RenderMode = ToolStripRenderMode.System;
            menu.Opening += delegate
            {
                ApplyMenuPalette();
            };

            ApplyPalette();
        }

        public void ApplyPalette()
        {
            BackColor = Palette.Input;
            ForeColor = Palette.Text;
            textBox.BackColor = Palette.Input;
            textBox.ForeColor = Palette.Text;
            arrowButton.BackColor = Palette.Input;
            arrowButton.ArrowColor = Palette.Muted;
            ApplyMenuPalette();
            Invalidate(true);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (textBox != null)
            {
                textBox.Font = Font;
            }
            LayoutChildren();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            LayoutChildren();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            textBox.Enabled = Enabled;
            arrowButton.Enabled = Enabled;
            ApplyPalette();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            textBox.Focus();
        }

        private void LayoutChildren()
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }
            int arrowWidth = 34;
            int textHeight = Math.Min(24, Math.Max(18, Height - 12));
            textBox.Location = new Point(0, Math.Max(4, (Height - textHeight) / 2 + 1));
            textBox.Size = new Size(Math.Max(20, Width - arrowWidth - 4), textHeight);
            arrowButton.Location = new Point(Width - arrowWidth, 0);
            arrowButton.Size = new Size(arrowWidth, Height);
        }

        private void ShowPathMenu()
        {
            menu.Items.Clear();
            if (Items.Count == 0)
            {
                ToolStripMenuItem empty = new ToolStripMenuItem("没有已添加路径");
                empty.Enabled = false;
                menu.Items.Add(empty);
            }
            else
            {
                for (int i = 0; i < Items.Count; i++)
                {
                    string value = Items[i];
                    ToolStripMenuItem item = new ToolStripMenuItem(value);
                    item.AutoToolTip = true;
                    item.ToolTipText = value;
                    item.Click += delegate { Text = value; textBox.SelectionStart = textBox.TextLength; };
                    menu.Items.Add(item);
                }
            }
            ApplyMenuPalette();
            menu.Show(this, new Point(0, Height + 2));
        }

        private void ApplyMenuPalette()
        {
            if (menu == null)
            {
                return;
            }
            menu.BackColor = Palette.PanelRaised;
            menu.ForeColor = Palette.Text;
            for (int i = 0; i < menu.Items.Count; i++)
            {
                menu.Items[i].BackColor = Palette.PanelRaised;
                menu.Items[i].ForeColor = Palette.Text;
                menu.Items[i].Font = Font;
            }
        }
    }

    internal sealed class DropArrowButton : Control
    {
        public Color ArrowColor = Palette.Muted;
        private bool hover;

        public DropArrowButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush background = new SolidBrush(Palette.Input))
            {
                e.Graphics.FillRectangle(background, ClientRectangle);
            }

            Color arrow = hover ? Palette.Text : ArrowColor;
            Point center = new Point(Width / 2, Height / 2 + 1);
            Point[] points = new[]
            {
                new Point(center.X - 5, center.Y - 3),
                new Point(center.X + 5, center.Y - 3),
                new Point(center.X, center.Y + 4),
            };
            using (SolidBrush brush = new SolidBrush(arrow))
            {
                e.Graphics.FillPolygon(brush, points);
            }
        }
    }

    internal sealed class ThemeSwitch : CheckBox
    {
        public Color TrackColor = Palette.PanelRaised;
        public Color KnobColor = Palette.Window;
        public Color TextColor = Palette.Text;

        public ThemeSwitch()
        {
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Text = "亮色";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width <= 0 || Height <= 0)
            {
                return;
            }
            using (GraphicsPath path = RoundedButtonPath(new Rectangle(0, 0, Width, Height), Height / 2))
            {
                Region = new Region(path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color background = Parent == null ? Palette.Window : Parent.BackColor;
            e.Graphics.Clear(background);

            Rectangle track = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = RoundedButtonPath(track, Height / 2))
            using (SolidBrush brush = new SolidBrush(TrackColor))
            using (Pen pen = new Pen(Palette.Line))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }

            int knobSize = Height - 10;
            int knobX = Checked ? Width - knobSize - 6 : 6;
            Rectangle knob = new Rectangle(knobX, 5, knobSize, knobSize);
            using (SolidBrush brush = new SolidBrush(KnobColor))
            {
                e.Graphics.FillEllipse(brush, knob);
            }

            string label = Checked ? "白色" : "黑色";
            Rectangle textRect = Checked ? new Rectangle(10, 0, Width - knobSize - 16, Height) : new Rectangle(knobSize + 12, 0, Width - knobSize - 16, Height);
            TextRenderer.DrawText(e.Graphics, label, Font, textRect, TextColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private static GraphicsPath RoundedButtonPath(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class StatusDot : Control
    {
        public Color DotColor = Palette.Green;

        public StatusDot()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int size = Math.Min(Width, Height) - 4;
            Rectangle rect = new Rectangle(2, 2, size, size);
            using (SolidBrush glow = new SolidBrush(Color.FromArgb(45, DotColor)))
            using (SolidBrush fill = new SolidBrush(DotColor))
            {
                e.Graphics.FillEllipse(glow, 0, 0, Width - 1, Height - 1);
                e.Graphics.FillEllipse(fill, rect);
            }
        }
    }
}
