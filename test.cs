using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

class Tests {
    static void Check(bool ok, string label) {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }
    static void Shot(string name, Color color) {
        using (var b = new Bitmap(24, 12)) {
            b.SetPixel(0, 0, color);
            b.Save(name, System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    [STAThread]
    static void Main() {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "倒序 test " + Guid.NewGuid()));
        try {
            string a = Path.Combine(root.FullName,"一.png"), b = Path.Combine(root.FullName,"二.PNG");
            Shot(Path.Combine(root.FullName,"old.png"),Color.Black);
            var job = new Album(root.FullName);
            var dest = job.Output;
            Check(job.Scan()==0 && Directory.GetFiles(dest).Length==0, "ignore old files");
            Shot(a,Color.Red);
            Shot(b,Color.Blue);
            File.SetCreationTimeUtc(a,File.GetCreationTimeUtc(b).AddMilliseconds(-1));
            File.WriteAllText(Path.Combine(root.FullName,"ignore.txt"),"ignore");
            Check(job.Scan()==2 && job.Scan()==0,"burst, ignore unrelated files and duplicates");
            var names=Directory.GetFiles(dest).OrderBy(p=>p).ToArray();
            Check(names.Length==2 && File.ReadAllBytes(names[0]).SequenceEqual(File.ReadAllBytes(b)) &&
                File.ReadAllBytes(names[1]).SequenceEqual(File.ReadAllBytes(a)), "ascending newest first, original bytes preserved");
            job = new Album(root.FullName);
            string c=Path.Combine(root.FullName,"new.png");
            Shot(c,Color.Green);
            using (var locked=File.Open(c,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {
                Check(job.Scan()==0, "skip busy file");
            }
            Check(job.Scan()==1 && Directory.GetFiles(dest).OrderBy(p=>p).First().EndsWith("999999997.png"), "retry and resume after restart");
            File.WriteAllText(Path.Combine(dest,"999999996.png"),"keep");
            File.WriteAllText(Path.Combine(root.FullName,"empty.png"),"");
            Shot(Path.Combine(root.FullName,"more.png"),Color.White);
            Check(job.Scan()==1 && File.Exists(Path.Combine(dest,"999999995.png")) &&
                File.ReadAllText(Path.Combine(dest,"999999996.png"))=="keep" && job.Busy,"skip empty file and protect collision");
            File.WriteAllText(Path.Combine(dest,"000000000.png"),"keep");
            job = new Album(root.FullName);
            Shot(Path.Combine(root.FullName,"last.png"),Color.Pink);
            try { job.Scan(); throw new Exception("expected exhaustion"); }
            catch (InvalidOperationException) { Check(Directory.GetFiles(dest).Length==6,"counter exhaustion"); }
            string action=root.CreateSubdirectory("ShareX action").FullName;
            string first=Path.Combine(action,"截图 1.PNG"), second=Path.Combine(action,"截图 2.png");
            Shot(first,Color.Green);
            Shot(second,Color.Red);
            Album.Link(first);
            Album.Link(second);
            string newest=Path.Combine(action,"倒序截图","999999998.png");
            Check(File.ReadAllBytes(newest).SequenceEqual(File.ReadAllBytes(second)), "action newest first");
            using (var stream=File.OpenWrite(second)) stream.SetLength(12);
            Check(new FileInfo(newest).Length==12,"shared file data");
            File.Delete(newest);
            Check(File.Exists(second),"removing link preserves source");
            try { Album.Link(Path.Combine(root.FullName,"ignore.txt")); throw new Exception("expected invalid file"); }
            catch (ArgumentException) { Check(true,"reject non-image extension"); }
            using (var window=new MainWindow()) {
                window.Show(); Application.DoEvents();
                Check(window.Visible && window.Controls.Count>3,"window opens");
                string sample=root.CreateSubdirectory("模拟 ShareX").FullName;
                window.Controls.OfType<TextBox>().Single().Text=sample;
                var start=window.Controls.OfType<Button>().Single(x=>x.Text=="开始监听");
                start.PerformClick();
                Shot(Path.Combine(sample,"capture.png"),Color.Navy);
                System.Threading.Thread.Sleep(1100);
                Application.DoEvents();
                string output=Path.Combine(sample,"倒序截图");
                Check(File.Exists(Path.Combine(output,"999999999.png")),"start and automatic copy");
                start.PerformClick();
                Shot(Path.Combine(sample,"stopped.png"),Color.Aqua);
                System.Threading.Thread.Sleep(1100);
                Application.DoEvents();
                Check(Directory.GetFiles(output).Length==1,"stop");
                window.Close();
            }
        } finally { root.Delete(true); }
    }
}
