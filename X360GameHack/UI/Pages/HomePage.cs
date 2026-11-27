using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using X360GameHack.Core.Formats;
using X360GameHack.Core.Net;
using X360GameHack.Core.Services;

namespace X360GameHack.UI.Pages
{
    public sealed class HomePage : PageBase
    {
        public override string Title => "Xbox 360 / Original Xbox";
        public override string Subtitle => "Drop a game file, disc image or package to get started.";
        public override string PageGlyph => Glyph.Home;

        private readonly VStack _recent;
        private readonly TextBlock _consoleState;

        public HomePage()
        {
            Into = AddSection("Games", Glyph.Game);
            var drop = new DropZone
            {
                Hint = "Drop a file here or click to browse",
                SubHint = "XEX executables  •  STFS packages (GOD, XBLA, DLC, TU)  •  Saves  •  ISO / XISO\n" +
                          "Original Xbox XBE  •  Xbox drive images (original Xbox and Xbox 360)\n" +
                          "Drop several ISOs at once for bulk extraction, or folders of packages to install them.",
                Height = Theme.S(190)
            };
            drop.Click += (s, e) => MainForm.Instance.OpenWithDialog();
            drop.FilesDropped += f => MainForm.Instance.OpenDropped(f);
            Into.Controls.Add(drop);

            var cols = AddColumns(3, 260);
            Tile(cols, Glyph.Disc, "ISO / GOD conversion", "Extract and convert Xbox disc backups.", typeof(IsoPage));
            Tile(cols, Glyph.Package, "Xbox packages", "Inspect packages, arcade games, DLC and content.", typeof(PackagePage));
            Tile(cols, Glyph.Download, "Title updates", "Find and manage title updates.", typeof(TitleUpdatePage));
            Tile(cols, Glyph.Usb, "Install to USB / console", "Organize supported Xbox content.", typeof(SetupPage));
            Tile(cols, Glyph.Game, "Original Xbox", "Original Xbox game and XBE tools.", typeof(XbePage));
            Tile(cols, Glyph.Play, "Xenia", "Xbox 360 PC emulation tools.", typeof(XeniaPage));
            Into = AddSection("Files & console", Glyph.Network);
            cols=AddColumns(3,260);
            Tile(cols, Glyph.Network, "Neighborhood", "Browse, upload and launch over XBDM.", typeof(NeighborhoodPage));
            Tile(cols, Glyph.Globe, "FTP", "Shared device file browser.", typeof(FtpPage));
            Tile(cols, Glyph.Hdd, "Xbox hard drives", "Inspect Xbox drive partitions and files.", typeof(DriveExplorerPage));
            Tile(cols, Glyph.Console, "Console information", "System information, screenshots and control.", typeof(ConsolePage));
            Tile(cols, Glyph.Info, "Device health", "Read and log temperatures with JRPC2.", typeof(BenchHealthPage));
            Tile(cols, Glyph.Settings, "Console setup", "Xbox-specific setup and plugins.", typeof(SetupPage));
            Into=AddSection("Saves & profiles",Glyph.Save);
            cols=AddColumns(3,260);
            Tile(cols,Glyph.Save,"Saves","Manage game save packages.",typeof(SavePage));
            Tile(cols,Glyph.Profile,"Profiles","Manage Xbox profiles.",typeof(ProfilePage));
            Into=AddSection("Advanced",Glyph.Bug);
            cols=AddColumns(3,260);
            Tile(cols,Glyph.Code,"XEX tool","Inspect and modify Xbox executable files.",typeof(XexPage));
            Tile(cols,Glyph.Edit,"Disassembler","Inspect executable instructions.",typeof(XexHackerPage));
            Tile(cols,Glyph.Memory,"Peek Poker","Live RAM inspection and editing.",typeof(PeekPokePage));
            Tile(cols,Glyph.Bug,"Debugger","Advanced code debugging.",typeof(DebuggerPage));
            Tile(cols,Glyph.Flash,"Flash tools","Xbox-specific firmware utilities.",typeof(FlashToolsPage));
            Tile(cols,Glyph.Hdd,"Flash dumps — risky","Inspect firmware backups. Incorrect writes can brick the console.",typeof(NandPage));
            Tile(cols,Glyph.Unlock,"Mods","Existing advanced Xbox mods.",typeof(ModsPage));
            Tile(cols,Glyph.Help,"Help","Xbox tool guidance.",typeof(HelpPage));
            Into=AddSection("Recent & status",Glyph.Info);
            var two = AddColumns(2, 380);
            var recentCard = AddCard("Recent files", "Click to reopen.", Glyph.Library, two);
            _recent = new VStack { Spacing = Theme.S(2) };
            recentCard.Add(_recent);

            var consoleCard = AddCard("Console", null, Glyph.Console, two);
            _consoleState = new TextBlock("", Theme.Body, Theme.TextDim);
            consoleCard.Add(_consoleState);
            Buttons(consoleCard,
                Btn("Connect over XBDM", Glyph.Link, () => MainForm.Instance.Navigate(typeof(NeighborhoodPage)), BtnKind.Primary),
                Btn("Console info", Glyph.Info, () => MainForm.Instance.Navigate(typeof(ConsolePage))));
            Hooks.ConsoleChanged(this, RefreshConsole);
        }

        private void Tile(Columns parent, string glyph, string title, string text, Type page, Action then = null)
        {
            var card = new Card(title, text, glyph) { Cursor = Cursors.Hand, Interactive = true };
            card.Click += (s, e) => { MainForm.Instance.Navigate(page); then?.Invoke(); };
            parent.Add(card);
        }

        public override void OnActivated()
        {
            RefreshRecent();
            RefreshConsole();
        }

        private void RefreshConsole()
        {
            _consoleState.Text = ConsoleService.IsConnected
                ? "Connected to " + (ConsoleService.Name.Length > 0 ? ConsoleService.Name + " at " : "") + ConsoleService.Ip + "."
                : "Not connected. Load xbdm.xex as a DashLaunch plugin, then connect from the Neighborhood page.";
        }

        private void RefreshRecent()
        {
            _recent.SuspendLayout();
            foreach (Control c in _recent.Controls.Cast<Control>().ToList()) { _recent.Controls.Remove(c); c.Dispose(); }
            var files = AppSettings.Current.RecentFiles.Where(File.Exists).Take(8).ToList();
            if (files.Count == 0) _recent.Add(new TextBlock("Nothing yet - files you open show up here.", Theme.Body, Theme.TextFaint));
            foreach (var f in files)
            {
                string path = f;
                var b = new XButton(Path.GetFileName(f) + "   —   " + Path.GetDirectoryName(f), Glyph.Document, BtnKind.Ghost)
                {
                    LeftAlign = true, Height = Theme.S(32)
                };
                Tip.Set(b, f);
                b.Click += (s, e) => WorkingFile.Set(path);
                _recent.Add(b);
            }
            _recent.ResumeLayout();
            _recent.PerformLayout();
        }
    }
}
