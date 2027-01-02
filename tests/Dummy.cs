using System.IO; using System.Net; using System.Net.Sockets; using System.Text; using System.Threading;
static class F { static void Main(string[] a){ if(a.Length>1&&a[0]=="serve"){ Serve(int.Parse(a[1])); return; } if(a.Length>0) File.WriteAllText(a[0], string.Join("|",a)); Thread.Sleep(180000); }
  // Stands in for TFT Item Helper: stops when asked to quit, after a short pause for saving.
  static void Serve(int port){ var l=new TcpListener(IPAddress.Loopback,port); l.Start(); new Thread(()=>{ Thread.Sleep(180000); System.Environment.Exit(1); }){IsBackground=true}.Start();
    while(true) using(var c=l.AcceptTcpClient()){ var s=c.GetStream(); string got=""; var b=new byte[4096]; int n; while(!got.Contains("}")&&(n=s.Read(b,0,b.Length))>0){ got+=Encoding.ASCII.GetString(b,0,n); if(got.Contains("100-continue")&&!got.Contains("}")){ var k=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n"); s.Write(k,0,k.Length); } }
      var o=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{}"); s.Write(o,0,o.Length); if(got.StartsWith("POST /api/act")&&got.Contains("\"quit\"")){ Thread.Sleep(1500); return; } } } }
