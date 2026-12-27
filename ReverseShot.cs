using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Timer = System.Windows.Forms.Timer;
using System.Windows.Forms;

class Album {
    readonly DirectoryInfo source;
    readonly HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public readonly string Output;
    public string Last;
    public bool Busy;
    int next = 999999999;

    public Album(string folder, bool watch=true) {
        source = new DirectoryInfo(folder);
        if (watch) foreach (var f in Images()) seen.Add(f.Name);
        Output = Path.Combine(source.FullName, "倒序截图");
        var dir = Directory.CreateDirectory(Output);
        if ((dir.Attributes & FileAttributes.ReparsePoint)!=0)
            throw new IOException("输出目录不能是链接，请检查倒序截图文件夹。");
        foreach (var f in dir.EnumerateFiles()) {
            string stem = Path.GetFileNameWithoutExtension(f.Name);
            int n;
            if (stem.Length==9 && int.TryParse(stem, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out n))
                next = Math.Min(next, n-1);
        }
    }

    static bool IsImage(FileInfo file) {
        switch (file.Extension.ToLowerInvariant()) {
            case ".png": case ".jpg": case ".jpeg": case ".webp": case ".gif": case ".bmp":
                return (file.Attributes & FileAttributes.ReparsePoint)==0;
            default: return false;
        }
    }

    IEnumerable<FileInfo> Images() {
        return source.EnumerateFiles().Where(IsImage);
    }

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateHardLink(string link, string existing, IntPtr reserved);

    string NextName(FileInfo file) {
        if (next<0) throw new InvalidOperationException("编号已用完，请更换截图目录。");
        return next.ToString("D9")+file.Extension.ToLowerInvariant();
    }

    public static void Link(string path) {
        var file=new FileInfo(path);
        if (!file.Exists || !IsImage(file) || file.Length==0 ||
            file.Directory.Name.Equals("倒序截图", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Expected a nonempty screenshot outside the output folder.");
        using (var gate=new Mutex(false,@"Local\ReverseShot.Action")) {
            try {
                if (!gate.WaitOne(15000)) throw new TimeoutException("Action busy");
            } catch (AbandonedMutexException) { /* Previous action exited while holding the mutex. */ }
            try {
                var album=new Album(file.DirectoryName,false);
                string dest=Path.Combine(album.Output,album.NextName(file));
                if (!CreateHardLink(dest,file.FullName,IntPtr.Zero))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            } finally { gate.ReleaseMutex(); }
        }
    }

    public int Scan() {
        int count=0;
        Busy=false;
        var files=Images().ToArray();
        seen.IntersectWith(files.Select(f=>f.Name));
        foreach (var file in files.Where(f=>!seen.Contains(f.Name)).OrderBy(f=>f.CreationTimeUtc)
                    .ThenBy(f=>f.LastWriteTimeUtc).ThenBy(f=>f.Name,StringComparer.OrdinalIgnoreCase)) {
            FileStream input;
            try { input=file.Open(FileMode.Open,FileAccess.Read,FileShare.None); }
            catch (FileNotFoundException) { continue; }
            catch (IOException e) {
                if ((e.HResult & 65535)!=32 && (e.HResult & 65535)!=33) throw;
                Busy=true;
                continue;
            }
            using (input) {
                if (input.Length==0) { Busy=true; continue; }
                string temp=Path.Combine(Output,Guid.NewGuid().ToString("N")+".tmp");
                try {
                    using (var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
                        input.CopyTo(stream);
                    while (true) {
                        string name=NextName(file);
                        string path=Path.Combine(Output,name);
                        try { File.Move(temp,path); }
                        catch (IOException) {
                            if (!File.Exists(path)) throw;
                            next--;
                            continue;
                        }
                        Last=name;
                        next--;
                        break;
                    }
                } finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            seen.Add(file.Name);
            count++;
        }
        return count;
    }
}

class MainWindow : Form {
    readonly TextBox folder = new TextBox { ReadOnly=true, TabStop=false };
    readonly Button choose = new Button { Text="选择目录…" };
    readonly Button start = new Button { Text="开始监听", BackColor=Color.FromArgb(15,104,95), ForeColor=Color.White, FlatStyle=FlatStyle.Flat };
    readonly Button open = new Button { Text="打开倒序截图", Enabled=false };
    readonly Label status = new Label { Text="尚未开始。只复制启动后新增的图片，原图保留。" };
    readonly Timer timer = new Timer { Interval=850 };
    Album album;
    int total;

    public MainWindow() {
        Text="倒序截图";
        Font=new Font("Microsoft YaHei UI",10);
        BackColor=Color.White;
        ForeColor=Color.FromArgb(31,51,58);
        ClientSize=new Size(572,244);
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        var title=new Label { Text="按名称升序，最新截图排在前面",Font=new Font(Font.FontFamily,14,FontStyle.Bold) };
        var label=new Label { Text="截图来源目录" };
        folder.Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"Screenshots");
        title.SetBounds(22,18,525,37);
        label.SetBounds(23,64,260,24);
        folder.SetBounds(25,91,410,30);
        choose.SetBounds(443,88,104,33);
        status.SetBounds(23,133,530,45);
        start.SetBounds(25,184,143,39);
        open.SetBounds(180,184,158,39);
        var setup=new Button { Text="ShareX 接入说明" };
        setup.SetBounds(351,184,196,39);
        setup.Click+=delegate {
            using (var dialog=new Form {Text="ShareX · 任务设置 → 动作 → 添加",Font=Font,
                    ClientSize=new Size(565,290),StartPosition=FormStartPosition.CenterParent}) {
                var info=new Label {Text="文件路径（选中后按 Ctrl+C 复制）"};
                info.SetBounds(18,15,530,26);
                var path=new TextBox {Text=Application.ExecutablePath,ReadOnly=true,AccessibleName="程序路径"};
                path.SetBounds(18,45,530,30);
                var help=new Label {Text="参数保留默认值 \"$input\"，输出扩展名留空。勾选隐藏窗口，关闭删除输入文件。保存并启用动作。\r\n\r\n在「截图后任务」勾选「保存图像到文件」和「执行动作」。关闭本工具即可，不要同时监听。\r\n\r\n在原目录下的「倒序截图」按名称升序查看。需支持硬链接，两个名称共用数据，原地编辑会影响两处。"};
                help.SetBounds(18,89,530,195);
                dialog.Controls.AddRange(new Control[]{info,path,help});
                dialog.ShowDialog(this);
            }
        };
        Controls.AddRange(new Control[]{title,label,folder,choose,status,start,open,setup});
        folder.AccessibleName=label.Text;
        choose.Click+=delegate {
            using (var d=new FolderBrowserDialog {SelectedPath=folder.Text,Description="选择 ShareX 实际保存截图的文件夹"}) {
                if (d.ShowDialog()!=DialogResult.OK) return;
                folder.Text=d.SelectedPath;
                open.Enabled=false;
                status.Text="点击开始监听，仅处理此目录下的新图片。";
            }
        };
        start.Click+=delegate {
            if (timer.Enabled) { Stop(); return; }
            try {
                album=new Album(folder.Text);
                total=0;
                choose.Enabled=false;
                open.Enabled=true;
                start.Text="停止监听";
                status.Text="监听中，等待新截图。可以最小化窗口。";
                timer.Start();
            } catch (Exception e) { Error(e); }
        };
        open.Click+=delegate {
            try { Process.Start("explorer.exe", "\"" + album.Output + "\""); }
            catch (Exception e) { Error(e); }
        };
        timer.Tick+=delegate {
            try {
                total+=album.Scan();
                status.Text=String.Format("监听中   ·   已复制 {0} 张   {1}",total,
                    album.Busy ? "等待图片写入完成…" : total>0 ? "最新文件   "+album.Last : "等待新截图");
            } catch (Exception e) { Error(e); }
        };
        FormClosed+=delegate { timer.Dispose(); };
    }

    void Stop() {
        timer.Stop();
        choose.Enabled=true;
        start.Text="开始监听";
        status.Text="已停止，本次复制 "+total+" 张。";
    }
    void Error(Exception e) {
        Stop();
        MessageBox.Show(this,e.Message,"操作未完成",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    }
    [STAThread]
    static void Main(string[] args) {
        if (args.Length>0) {
            try {
                if (args.Length!=1) throw new ArgumentException("Expected one image path.");
                Album.Link(args[0]);
            } catch (Exception e) {
                Environment.ExitCode=1;
                try {
                    var dir=Directory.CreateDirectory(Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ReverseShot"));
                    File.WriteAllText(Path.Combine(dir.FullName,"last-error.txt"),DateTime.Now+" "+e.Message);
                } catch (Exception) { Debug.WriteLine(e.Message); }
            }
            return;
        }
        bool first;
        using (var session=new System.Threading.Mutex(false,"Local\\IdeaRadar.ReverseShot",out first)) {
            if (!first) { MessageBox.Show("倒序截图已经在运行，请查看任务栏。"); return; }
            Application.EnableVisualStyles();
            Application.Run(new MainWindow());
        }
    }
}
