using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

public enum NetMode { Offline, Host, Client }

// Tarmoq holati: offline (yakka), xost yoki mijoz.
public static class Net
{
    public static NetMode Mode = NetMode.Offline;
    public static int LocalId;
    public static bool Online => Mode != NetMode.Offline;
    public static bool IsHost => Mode == NetMode.Host;
    public static bool IsClient => Mode == NetMode.Client;
    // Dunyoni (zombilar, raundlar) boshqaradimi: yakka o'yinda yoki xostda — ha
    public static bool IsAuthority => Mode != NetMode.Client;
}

public enum Msg : byte
{
    Hello = 1, Welcome, Lobby, Full, Start, State, Snapshot, Hit, Explode, Area, ShotFx, Reward, Damage,
    ZombieDied, BuildReq, BuildAct, SellReq, PowerTaken, RoundEnd, GameOver, Victory, ExfilReq, StartRoundReq, Fx, Bye, ArenaPose, ArenaShot, ArenaFrame, ArenaReload, ArenaMarker, RelayStage, ArenaBuy
}

public static class NetIO
{
    public static void W(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
    public static Vector3 V(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    public static byte[] Pack(Msg type, Action<BinaryWriter> body = null)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((byte)type);
        body?.Invoke(w);
        w.Flush();
        return ms.ToArray();
    }

    public static List<string> LocalIPv4()
    {
        var list = new List<string>();
        try
        {
            foreach (var a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) list.Add(a.ToString());
        }
        catch { }
        return list;
    }
}

// TCP transport: xost 4 tagacha ulanishni qabul qiladi, har bir xabar [uzunlik][ma'lumot] shaklida.
public class NetTransport
{
    public const int Port = 7777;

    class Peer
    {
        public int id;
        public TcpClient tcp;
        public NetworkStream stream;
        public readonly object writeLock = new object();
        public volatile bool alive = true;
    }

    public readonly ConcurrentQueue<(int peer, byte[] data)> Incoming = new ConcurrentQueue<(int, byte[])>();
    public readonly ConcurrentQueue<int> Disconnected = new ConcurrentQueue<int>();

    readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
    TcpListener listener;
    volatile bool running;
    int nextId;

    public bool StartHost(out string error)
    {
        error = null;
        try
        {
            listener = new TcpListener(IPAddress.Any, Port);
            listener.Start();
            running = true;
            new Thread(AcceptLoop) { IsBackground = true, Name = "NetAccept" }.Start();
            return true;
        }
        catch (Exception e)
        {
            error = "Xost ochilmadi: " + e.Message;
            return false;
        }
    }

    void AcceptLoop()
    {
        while (running)
        {
            try
            {
                var c = listener.AcceptTcpClient();
                c.NoDelay = true;
                var p = new Peer { id = Interlocked.Increment(ref nextId), tcp = c, stream = c.GetStream() };
                lock (peers) peers[p.id] = p;
                StartReader(p);
            }
            catch
            {
                if (!running) break;
            }
        }
    }

    public bool Connect(string ip, out string error)
    {
        error = null;
        try
        {
            running = true;
            var c = new TcpClient();
            var ar = c.BeginConnect(ip, Port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(2500))
            {
                c.Close();
                error = "Ulanib bo'lmadi (javob yo'q): " + ip;
                return false;
            }
            c.EndConnect(ar);
            c.NoDelay = true;
            var p = new Peer { id = 0, tcp = c, stream = c.GetStream() };
            lock (peers) peers[0] = p;
            StartReader(p);
            return true;
        }
        catch (Exception e)
        {
            error = "Ulanib bo'lmadi: " + e.Message;
            return false;
        }
    }

    void StartReader(Peer p)
    {
        new Thread(() =>
        {
            try
            {
                var br = new BinaryReader(p.stream);
                while (running && p.alive)
                {
                    int len = br.ReadInt32();
                    if (len <= 0 || len > (1 << 22)) break;
                    var data = br.ReadBytes(len);
                    if (data.Length != len) break;
                    Incoming.Enqueue((p.id, data));
                }
            }
            catch { }
            Drop(p.id);
        }) { IsBackground = true, Name = "NetRead" + p.id }.Start();
    }

    public void Send(int peerId, byte[] data)
    {
        Peer p;
        lock (peers) peers.TryGetValue(peerId, out p);
        if (p == null || !p.alive) return;
        try
        {
            lock (p.writeLock)
            {
                var len = BitConverter.GetBytes(data.Length);
                p.stream.Write(len, 0, 4);
                p.stream.Write(data, 0, data.Length);
            }
        }
        catch { Drop(peerId); }
    }

    public void Broadcast(byte[] data, int except = -1)
    {
        List<int> ids;
        lock (peers) ids = new List<int>(peers.Keys);
        foreach (var id in ids)
            if (id != except) Send(id, data);
    }

    public void Drop(int peerId)
    {
        Peer p;
        lock (peers)
        {
            if (!peers.TryGetValue(peerId, out p)) return;
            peers.Remove(peerId);
        }
        p.alive = false;
        try { p.tcp.Close(); } catch { }
        Disconnected.Enqueue(peerId);
    }

    public void Stop()
    {
        running = false;
        try { listener?.Stop(); } catch { }
        List<int> ids;
        lock (peers) ids = new List<int>(peers.Keys);
        foreach (var id in ids) Drop(id);
    }
}

// Tarmoqdagi o'yinlarni avtomatik topish (UDP broadcast, 7778-port).
public class NetDiscovery
{
    const int Port = 7778;
    const string Ask = "ZQ?";

    UdpClient udp;
    volatile bool running;
    public volatile string Info = "";
    public readonly ConcurrentDictionary<string, (string info, DateTime time, int ms)> Found = new ConcurrentDictionary<string, (string, DateTime, int)>();
    DateTime lastAsk = DateTime.UtcNow;

    public void StartResponder()
    {
        try
        {
            udp = new UdpClient(new IPEndPoint(IPAddress.Any, Port));
            running = true;
            new Thread(() =>
            {
                while (running)
                {
                    try
                    {
                        var ep = new IPEndPoint(IPAddress.Any, 0);
                        var data = udp.Receive(ref ep);
                        if (Encoding.UTF8.GetString(data) == Ask)
                        {
                            var reply = Encoding.UTF8.GetBytes("ZQ!" + Info);
                            udp.Send(reply, reply.Length, ep);
                        }
                    }
                    catch { if (!running) break; }
                }
            }) { IsBackground = true, Name = "NetDiscoverHost" }.Start();
        }
        catch (Exception e) { Debug.LogWarning("Discovery responder: " + e.Message); }
    }

    public void StartSearch()
    {
        try
        {
            udp = new UdpClient(0) { EnableBroadcast = true };
            running = true;
            new Thread(() =>
            {
                while (running)
                {
                    try
                    {
                        var ep = new IPEndPoint(IPAddress.Any, 0);
                        var text = Encoding.UTF8.GetString(udp.Receive(ref ep));
                        // ping: oxirgi so'rovdan javobgacha o'tgan vaqt (ms)
                        if (text.StartsWith("ZQ!")) Found[ep.Address.ToString()] = (text.Substring(3), DateTime.UtcNow, (int)Math.Max(1, (DateTime.UtcNow - lastAsk).TotalMilliseconds));
                    }
                    catch { if (!running) break; }
                }
            }) { IsBackground = true, Name = "NetDiscoverClient" }.Start();
        }
        catch (Exception e) { Debug.LogWarning("Discovery search: " + e.Message); }
    }

    public void Ping()
    {
        if (udp == null) return;
        var data = Encoding.UTF8.GetBytes(Ask);
        lastAsk = DateTime.UtcNow;
        try { udp.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, Port)); } catch { }
        // Har bir tarmoq kartasining subnet broadcast manziliga ham (masalan 192.168.1.255)
        foreach (var ip in NetIO.LocalIPv4())
        {
            var parts = ip.Split('.');
            if (parts.Length != 4) continue;
            try { udp.Send(data, data.Length, new IPEndPoint(IPAddress.Parse($"{parts[0]}.{parts[1]}.{parts[2]}.255"), Port)); } catch { }
        }
    }

    public void Stop()
    {
        running = false;
        try { udp?.Close(); } catch { }
    }
}
