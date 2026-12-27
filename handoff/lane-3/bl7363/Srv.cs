using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Net; using System.Net.Sockets; using System.Text; using System.Threading; using System.Threading.Tasks;
// Loopback HTTP/1.1 and HTTP/2 (prior knowledge) server that reads the head, stops reading, then does the case's steps. Case i listens on basePort+i.
public static class Srv {
  static object gate = new object();
  static void Log(string s) { lock (gate) { Console.Out.WriteLine(s); Console.Out.Flush(); } }
  public static void Run(int port, string file) {
    string[] cases = File.ReadAllLines(file).Where(l => l.Trim().Length > 0).ToArray();
    for (int i = 0; i < cases.Length; i++) {
      string c = cases[i]; var l = new TcpListener(IPAddress.Any, port + i); l.Server.ReceiveBufferSize = 65536; l.Start();
      _ = Task.Run(async () => { int n = 0; while (true) { var k = await l.AcceptTcpClientAsync(); int me = ++n; _ = Task.Run(async () => { using (k) { k.NoDelay = true;
        try { if (c.StartsWith("h2")) await H2(c, me, k); else await H1(c, me, k); } catch (Exception e) { Log("[" + c + "] #" + me + " " + e.GetType().Name + " " + e.Message); } } }); } });
    }
    Log("ready"); Thread.Sleep(-1);
  }
  static byte[] A(string s) => Encoding.ASCII.GetBytes(s);
  static async Task H1(string c, int me, TcpClient k) {
    var s = k.GetStream(); string head = ""; byte[] one = new byte[1];
    while (!head.EndsWith("\r\n\r\n")) { if (await s.ReadAsync(one, 0, 1) == 0) return; head += (char)one[0]; }
    Log("[" + c + "] #" + me + " head " + head.Split('\r')[0]);
    if (me > 1 && !c.Contains("every")) { await s.WriteAsync(A("HTTP/1.1 200 OK\r\nContent-Length: 6\r\n\r\nagain\n")); await Task.Delay(500); return; }
    foreach (string st in c.Split(' ')[1].Split(',')) {
      if (st == "every") continue;
      if (st.StartsWith("w")) { await Task.Delay(int.Parse(st.Substring(1))); continue; }
      if (st == "413") await s.WriteAsync(A("HTTP/1.1 413 Too Large\r\nContent-Length: 4\r\nConnection: close\r\n\r\nbig\n"));
      if (st == "413k") await s.WriteAsync(A("HTTP/1.1 413 Too Large\r\nContent-Length: 4\r\n\r\nbig\n"));
      if (st == "413h") await s.WriteAsync(A("HTTP/1.1 413 Too Large\r\nContent-Length: 4\r\n\r\n"));
      if (st == "413c") await s.WriteAsync(A("HTTP/1.1 413 Too Large\r\nConnection: close\r\n\r\nbig\n"));
      if (st == "302") await s.WriteAsync(A("HTTP/1.1 302 Found\r\nLocation: /next\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"));
      if (st == "200") await s.WriteAsync(A("HTTP/1.1 200 OK\r\nContent-Length: 4\r\nConnection: close\r\n\r\nfin\n"));
      if (st == "200k") await s.WriteAsync(A("HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nfin\n"));
      if (st == "200h") await s.WriteAsync(A("HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\n"));
      if (st == "200c") await s.WriteAsync(A("HTTP/1.1 200 OK\r\nConnection: close\r\n\r\nfin\n"));
      if (st == "body") await s.WriteAsync(A("big\n"));
      if (st == "100") await s.WriteAsync(A("HTTP/1.1 100 Continue\r\n\r\n"));
      if (st == "junk") await s.WriteAsync(A("what is this\r\n\r\n"));
      if (st == "part") await s.WriteAsync(A("HTTP/1.1 41"));
      if (st == "fin") k.Client.Shutdown(SocketShutdown.Send);
      if (st == "rst") { k.Client.LingerState = new LingerOption(true, 0); k.Close(); return; }
      if (st.StartsWith("echo")) { await s.WriteAsync(A("HTTP/1.1 200 OK\r\n" + (st == "echoc" ? "Connection: close\r\n" : "Content-Length: 67108864\r\n") + "\r\n")); long n = 0; byte[] e = new byte[65536]; while (n < 67108864) { int g = await s.ReadAsync(e, 0, e.Length); if (g == 0) break; await s.WriteAsync(e, 0, g); n += g; } Log("[" + c + "] #" + me + " drained echo " + n); if (st == "echoc") return; await Task.Delay(1000); return; }
      if (st == "stay") { await Task.Delay(40000); return; }
      if (st == "drain") { long t = 0; byte[] b = new byte[65536]; int r; try { while ((r = await s.ReadAsync(b, 0, b.Length).WaitAsync(TimeSpan.FromSeconds(6))) > 0) t += r; Log("[" + c + "] #" + me + " drained " + t + " then end"); } catch (Exception e) { Log("[" + c + "] #" + me + " drained " + t + " then " + e.GetType().Name); if (!(e is TimeoutException)) return; } }
    }
  }
  static async Task F(Stream s, int type, int flags, int id, byte[] p) { byte[] f = new byte[9 + p.Length]; f[0] = (byte)(p.Length >> 16); f[1] = (byte)(p.Length >> 8); f[2] = (byte)p.Length; f[3] = (byte)type; f[4] = (byte)flags; f[8] = (byte)id; p.CopyTo(f, 9); await s.WriteAsync(f, 0, f.Length); }
  static byte[] W(int n) => new byte[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n };
  static async Task H2(string c, int me, TcpClient k) {
    var s = k.GetStream(); await s.ReadExactlyAsync(new byte[24]); await F(s, 4, 0, 0, new byte[0]);
    if (c.StartsWith("h2w")) { await F(s, 8, 0, 0, W(1 << 30)); }
    byte[] h = new byte[9]; int id = 1;
    while (true) { await s.ReadExactlyAsync(h); byte[] p = new byte[h[0] << 16 | h[1] << 8 | h[2]]; await s.ReadExactlyAsync(p); if (h[3] == 4 && (h[4] & 1) == 0) await F(s, 4, 1, 0, new byte[0]); if (h[3] == 1) { id = h[8]; break; } }
    Log("[" + c + "] #" + me + " headers on " + id);
    if (c.StartsWith("h2w")) await F(s, 8, 0, id, W(1 << 30));
    byte[] st413 = { 0x08, 3, (byte)'4', (byte)'1', (byte)'3' };
    if (me > 1) { await F(s, 1, 4, id, new byte[] { 0x88 }); await F(s, 0, 1, id, A("again\n")); await Task.Delay(500); return; }
    foreach (string st in c.Split(' ')[1].Split(',')) {
      if (st.StartsWith("w")) { await Task.Delay(int.Parse(st.Substring(1))); continue; }
      if (st == "413") { await F(s, 1, 4, id, st413); await F(s, 0, 1, id, A("big\n")); }
      if (st == "100") await F(s, 1, 4, id, new byte[] { 0x08, 3, (byte)'1', (byte)'0', (byte)'0' });
      if (st == "413o") { await F(s, 1, 4, id, st413); await F(s, 0, 0, id, A("big\n")); }
      if (st == "200") { await F(s, 1, 4, id, new byte[] { 0x88 }); await F(s, 0, 1, id, A("fin\n")); }
      if (st == "reset0") await F(s, 3, 0, id, W(0));
      if (st == "reset") await F(s, 3, 0, id, W(2));
      if (st == "goaway") { byte[] g = new byte[8]; W(id).CopyTo(g, 0); await F(s, 7, 0, 0, g); }
      if (st == "fin") k.Client.Shutdown(SocketShutdown.Send);
      if (st == "rst") { k.Client.LingerState = new LingerOption(true, 0); k.Close(); return; }
      if (st.StartsWith("echo")) { await s.WriteAsync(A("HTTP/1.1 200 OK\r\n" + (st == "echoc" ? "Connection: close\r\n" : "Content-Length: 67108864\r\n") + "\r\n")); long n = 0; byte[] e = new byte[65536]; while (n < 67108864) { int g = await s.ReadAsync(e, 0, e.Length); if (g == 0) break; await s.WriteAsync(e, 0, g); n += g; } Log("[" + c + "] #" + me + " drained echo " + n); if (st == "echoc") return; await Task.Delay(1000); return; }
      if (st == "stay") { await Task.Delay(40000); return; }
    }
  }
}
