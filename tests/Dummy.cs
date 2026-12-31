using System.IO; using System.Threading;
static class F { static void Main(string[] a){ if(a.Length>0) File.WriteAllText(a[0], string.Join("|",a)); Thread.Sleep(180000); } }
