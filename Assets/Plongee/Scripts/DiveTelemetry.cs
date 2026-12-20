using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace PlongeeVR
{
    /// <summary>
    /// Envoie l'état du plongeur en Wi-Fi (paquets UDP en JSON) au serveur du Mac, 5 fois par seconde.
    /// Aucun réglage n'est nécessaire : les paquets partent en diffusion sur le réseau et vers la passerelle
    /// (le Mac, quand il partage sa connexion), et aussi en IPv6 vers « tous les appareils du réseau » (ff02::1),
    /// seul chemin possible sur un partage de connexion d'iPhone. Sans réseau, le jeu continue normalement.
    /// </summary>
    public class DiveTelemetry : MonoBehaviour
    {
        public DiverController diver;
        public DiveComputer computer;
        public DiveSession session;
        public Breathing breathing;
        [Tooltip("Reçoit les paquets des autres casques et affiche les binômes.")]
        public BuddyManager buddies;

        public int port = 47810;
        public float interval = 0.2f;
        [Tooltip("Adresse fixe du serveur, facultative.")]
        public string serverAddress = "";

        // Coupe du fond le long de x, à la position z du plongeur : la page web dessine ce relief.
        const float ProfileMinX = -24f, ProfileStep = 1f;
        const int ProfileCount = 67;

        Socket socket, socket6;
        readonly List<IPEndPoint> targets = new();
        readonly List<IPEndPoint> targets6 = new();
        readonly StringBuilder sb = new(1200);
        readonly RaycastHit[] hits = new RaycastHit[8];
        readonly float[] profile = new float[ProfileCount];
        float timer, targetsTimer, profileTimer, profileZ = float.NaN;
        int seq;
        string id, deviceName;
        readonly byte[] receiveBuffer = new byte[4096];

        /// <summary>Identifiant court de ce casque (4 caractères hexadécimaux).</summary>
        public string Id => id;

        void Start()
        {
            id = ShortId(SystemInfo.deviceUniqueIdentifier);
            deviceName = SystemInfo.deviceName;
            try
            {
                socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { EnableBroadcast = true, Blocking = false };
                Bind(socket, IPAddress.Any);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Télémétrie IPv4 indisponible : " + e.Message);
            }
            try
            {
                socket6 = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
                socket6.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, true);
                Bind(socket6, IPAddress.IPv6Any);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Télémétrie IPv6 indisponible : " + e.Message);
            }
            if (socket == null && socket6 == null) enabled = false;
        }

        /// <summary>
        /// Le casque écoute sur le même port que le serveur : les autres casques lui parlent directement,
        /// et le serveur lui renvoie leurs paquets. Dans l'éditeur, le serveur tourne sur le même Mac : port libre.
        /// </summary>
        void Bind(Socket s, IPAddress any)
        {
            try { s.Bind(new IPEndPoint(any, Application.isEditor ? 0 : port)); }
            catch (Exception)
            {
                try { s.Bind(new IPEndPoint(any, 0)); } catch (Exception) { }
            }
        }

        void Receive(Socket s, IPAddress any)
        {
            if (s == null || buddies == null) return;
            for (int guard = 0; guard < 64; guard++)
            {
                try
                {
                    if (s.Available <= 0) return;
                    EndPoint from = new IPEndPoint(any, 0);
                    int n = s.ReceiveFrom(receiveBuffer, ref from);
                    if (n <= 0) continue;
                    string json = Encoding.UTF8.GetString(receiveBuffer, 0, n);
                    DpOrders orders = DpOrders.Parse(json, id);
                    if (orders != null) session.Apply(orders);
                    else buddies.Handle(json, id);
                }
                catch (Exception) { return; }
            }
        }

        void OnDestroy()
        {
            socket?.Close();
            socket6?.Close();
        }

        void Update()
        {
            Receive(socket, IPAddress.Any);
            Receive(socket6, IPAddress.IPv6Any);

            targetsTimer -= Time.unscaledDeltaTime;
            if (targetsTimer <= 0f) { targetsTimer = 10f; FindTargets(); }

            profileTimer -= Time.unscaledDeltaTime;
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = interval;

            bool withProfile = profileTimer <= 0f || float.IsNaN(profileZ) || Mathf.Abs(diver.head.position.z - profileZ) > 3f;
            if (withProfile) { profileTimer = 5f; SampleProfile(); }
            Send(BuildPacket(withProfile));
        }

        // ---------- réseau ----------

        void FindTargets()
        {
            targets.Clear();
            Add(IPAddress.Broadcast);
            var local = LocalAddress();
            if (local != null)
            {
                byte[] b = local.GetAddressBytes();
                Add(new IPAddress(new byte[] { b[0], b[1], b[2], 255 }));
                Add(new IPAddress(new byte[] { b[0], b[1], b[2], 1 })); // passerelle habituelle : le Mac en partage de connexion
            }
            if (Application.isEditor) Add(IPAddress.Loopback);
            if (!string.IsNullOrWhiteSpace(serverAddress) && IPAddress.TryParse(serverAddress.Trim(), out var fixedAddress)) Add(fixedAddress);

            // IPv6 : « tous les appareils » sur chaque carte réseau active (il faut préciser la carte).
            targets6.Clear();
            foreach (long scope in Ipv6Interfaces())
                targets6.Add(new IPEndPoint(new IPAddress(IPAddress.Parse("ff02::1").GetAddressBytes(), scope), port));

            void Add(IPAddress a)
            {
                var ep = new IPEndPoint(a, port);
                if (!targets.Contains(ep)) targets.Add(ep);
            }
        }

        static List<long> Ipv6Interfaces()
        {
            var list = new List<long>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (!ni.Supports(NetworkInterfaceComponent.IPv6)) continue;
                    long index = ni.GetIPProperties().GetIPv6Properties().Index;
                    if (index > 0 && !list.Contains(index)) list.Add(index);
                }
            }
            catch (Exception) { }
            // Liste des cartes illisible sur cet appareil : on essaie les premiers numéros de carte.
            if (list.Count == 0) for (long i = 1; i <= 24; i++) list.Add(i);
            return list;
        }

        static IPAddress LocalAddress()
        {
            // « Connecter » un socket UDP n'envoie rien : cela révèle seulement l'adresse de la carte Wi-Fi.
            try
            {
                using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                probe.Connect(new IPEndPoint(IPAddress.Parse("8.8.8.8"), 53));
                var a = ((IPEndPoint)probe.LocalEndPoint).Address;
                if (!IPAddress.IsLoopback(a) && !a.Equals(IPAddress.Any)) return a;
            }
            catch (Exception) { }
            try
            {
                foreach (var a in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) return a;
            }
            catch (Exception) { }
            return null;
        }

        void Send(string json)
        {
            byte[] data = Encoding.UTF8.GetBytes(json);
            if (socket != null)
                foreach (var ep in targets)
                {
                    try { socket.SendTo(data, ep); }
                    catch (Exception) { } // pas de Wi-Fi ou réseau injoignable : on réessaiera au prochain paquet
                }
            if (socket6 != null)
                foreach (var ep in targets6)
                {
                    try { socket6.SendTo(data, ep); }
                    catch (Exception) { }
                }
        }

        // ---------- données ----------

        void SampleProfile()
        {
            float z = diver.head.position.z;
            profileZ = z;
            for (int i = 0; i < ProfileCount; i++)
                profile[i] = FloorDepth(new Vector3(ProfileMinX + i * ProfileStep, -0.3f, z));
        }

        /// <summary>Profondeur du premier obstacle sous ce point (fond, roche, épave), en ignorant le plongeur.</summary>
        float FloorDepth(Vector3 from)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, 45f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (!(hits[i].collider is CharacterController) && hits[i].distance < best) best = hits[i].distance;
            return best == float.MaxValue ? -1f : -(from.y - best);
        }

        string BuildPacket(bool withProfile)
        {
            Vector3 h = diver.head.position, f = diver.head.forward;
            var s = diver.State;
            sb.Clear();
            sb.Append('{');
            Str("type", "diver"); Int("v", 1); Str("id", id); Str("device", deviceName); Str("app", Application.version); Int("seq", ++seq);
            Num("time", diver.DiveSeconds, 1);
            Num("depth", diver.Depth, 2); Num("maxDepth", diver.MaxDepth, 2); Num("ascent", diver.AscentRate, 1);
            Num("tank", s.TankBar, 1); Num("tankStart", s.Settings.StartBar, 0); Num("reserve", s.Settings.ReserveBar, 0);
            Num("consumption", computer.Consumption, 2); Int("toReserve", computer.MinutesToReserve);
            Int("noDeco", computer.NoDecoMinutes); Int("stop", computer.StopDepth);
            Bool("tooFast", computer.TooFast); Bool("inSafety", computer.InSafetyZone); Num("safetyLeft", computer.SafetyLeft, 0);
            Str("alert", computer.AlertText); Int("alertLevel", computer.AlertLevel);
            Num("bcd", s.BcdLitres(diver.Depth), 2); Num("bcdMax", DiverState.BcdMaxLitres, 0);
            Num("buoyancy", s.NetBuoyancyKg(diver.Depth, diver.LungLitres), 2);
            Num("effort", diver.Effort, 2); Num("lpm", diver.SurfaceLitresPerMinute, 1); Int("breaths", breathing.Exhales);
            Bool("inflating", diver.Inflating); Bool("venting", diver.Venting); Num("purge", diver.PurgeEfficiency, 2);
            Bool("lamp", diver.LampOn); Bool("active", diver.Active);
            Int("session", session.DpSession); Int("msgId", session.DpMessageId);
            Bool("ended", session.Ended); Str("endTitle", session.EndTitle); Str("endAdvice", session.EndAdvice);
            Num("x", h.x, 2); Num("y", h.y, 2); Num("z", h.z, 2);
            Num("fx", f.x, 3); Num("fy", f.y, 3); Num("fz", f.z, 3);
            Num("speed", diver.Velocity.magnitude, 2);
            Num("floor", FloorDepth(h + Vector3.down * 0.6f), 2);
            Num("battery", SystemInfo.batteryLevel, 2);
            if (withProfile)
            {
                sb.Append("\"profile\":{");
                Num("z", profileZ, 1); Num("x0", ProfileMinX, 1); Num("dx", ProfileStep, 2);
                sb.Append("\"depths\":[");
                for (int i = 0; i < ProfileCount; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(profile[i].ToString("0.0", CultureInfo.InvariantCulture));
                }
                sb.Append("]},");
            }
            sb.Length--; // dernière virgule
            sb.Append('}');
            return sb.ToString();
        }

        void Num(string key, float value, int decimals)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) value = 0f;
            Key(key);
            sb.Append(Math.Round(value, decimals).ToString(CultureInfo.InvariantCulture)).Append(',');
        }

        void Int(string key, int value) { Key(key); sb.Append(value.ToString(CultureInfo.InvariantCulture)).Append(','); }
        void Bool(string key, bool value) { Key(key); sb.Append(value ? "true" : "false").Append(','); }

        void Str(string key, string value)
        {
            Key(key);
            sb.Append('"');
            foreach (char c in value ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append(' ');
                else sb.Append(c);
            }
            sb.Append("\",");
        }

        void Key(string key) => sb.Append('"').Append(key).Append("\":");

        static string ShortId(string source)
        {
            uint hash = 2166136261;
            foreach (char c in source ?? "") hash = (hash ^ c) * 16777619;
            return (hash & 0xFFFF).ToString("X4");
        }
    }
}
