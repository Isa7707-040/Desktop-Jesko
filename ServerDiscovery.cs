using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace StoreSystem.Desktop
{
    /// <summary>Avtomatik topilgan server haqida ma'lumot.</summary>
    public class DiscoveredServer
    {
        public string Ip { get; set; } = "";
        public int HttpPort { get; set; } = 5050;
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Url => $"http://{Ip}:{HttpPort}/";
    }

    /// <summary>
    /// Tarmoqdagi JESKO serverni UDP broadcast orqali topadi.
    /// Desktop "JESKO_DISCOVERY_V1?" yuboradi, server "JESKO_DISCOVERY_V1!" + JSON bilan javob beradi.
    /// Shu tufayli foydalanuvchi IP manzilni qo'lda yozishi shart emas.
    /// </summary>
    public static class ServerDiscovery
    {
        public const int DiscoveryPort = 51999;
        private const string Probe = "JESKO_DISCOVERY_V1?";
        private const string ReplyPrefix = "JESKO_DISCOVERY_V1!";

        /// <summary>Tarmoqdan serverlarni qidiradi. Topilmasa bo'sh ro'yxat qaytaradi.</summary>
        public static async Task<List<DiscoveredServer>> DiscoverAsync(int timeoutMs = 1200)
        {
            var found = new List<DiscoveredServer>();
            var seen = new HashSet<string>();
            UdpClient? udp = null;
            try
            {
                udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.EnableBroadcast = true;
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));

                byte[] probe = Encoding.UTF8.GetBytes(Probe);

                // Umumiy broadcast
                try { await udp.SendAsync(probe, probe.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort)); } catch { }

                // Har bir tarmoq interfeysi uchun yo'naltirilgan (directed) broadcast
                foreach (var addr in DirectedBroadcasts())
                {
                    try { await udp.SendAsync(probe, probe.Length, new IPEndPoint(addr, DiscoveryPort)); } catch { }
                }

                var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (DateTime.UtcNow < deadline)
                {
                    int remaining = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    if (remaining <= 0) break;

                    var receiveTask = udp.ReceiveAsync();
                    var completed = await Task.WhenAny(receiveTask, Task.Delay(remaining));
                    if (completed != receiveTask) break; // vaqt tugadi

                    UdpReceiveResult res;
                    try { res = receiveTask.Result; } catch { continue; }

                    string text;
                    try { text = Encoding.UTF8.GetString(res.Buffer); } catch { continue; }
                    if (!text.StartsWith(ReplyPrefix, StringComparison.Ordinal)) continue;

                    try
                    {
                        var json = text.Substring(ReplyPrefix.Length);
                        var reply = JsonConvert.DeserializeObject<DiscoveryReply>(json);

                        int port = reply?.httpPort ?? 0;
                        if (port <= 0) port = 5050;
                        string ip = res.RemoteEndPoint.Address.ToString();
                        string name = string.IsNullOrWhiteSpace(reply?.name) ? ip : reply!.name!;

                        var srv = new DiscoveredServer
                        {
                            Ip = ip,
                            HttpPort = port,
                            Name = name,
                            Version = reply?.version ?? ""
                        };
                        if (seen.Add(srv.Url)) found.Add(srv);
                    }
                    catch { }
                }
            }
            catch { }
            finally
            {
                try { udp?.Close(); } catch { }
                try { udp?.Dispose(); } catch { }
            }
            return found;
        }

        // Har bir faol IPv4 interfeysning yo'naltirilgan broadcast manzilini hisoblaydi.
        private static List<IPAddress> DirectedBroadcasts()
        {
            var list = new List<IPAddress>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    var props = ni.GetIPProperties();
                    foreach (var ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var mask = ua.IPv4Mask;
                        if (mask == null) continue;
                        try
                        {
                            byte[] ip = ua.Address.GetAddressBytes();
                            byte[] m = mask.GetAddressBytes();
                            if (ip.Length != 4 || m.Length != 4) continue;
                            byte[] bc = new byte[4];
                            for (int i = 0; i < 4; i++)
                                bc[i] = (byte)(ip[i] | (m[i] ^ 255));
                            list.Add(new IPAddress(bc));
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return list;
        }

        private class DiscoveryReply
        {
            public string? app { get; set; }
            public string? name { get; set; }
            public int httpPort { get; set; }
            public string? version { get; set; }
        }
    }
}
