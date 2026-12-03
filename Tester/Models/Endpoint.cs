namespace Tester
{
    public sealed class Endpoint(uint ip, nuint handle)
    {
        public const uint BaseIp = 0xC0A80200;
        public const uint Host = BaseIp + 251;

        public uint Ip { get; } = ip;
        public nuint Handle { get; } = handle;
        public string Name => Ip == Host ? "Host" : $"Client {Ip & 255}";
        public string Address => Format(Ip);
        public long Sent { get; set; }
        public long Received { get; set; }

        public static string Format(uint ip)
        {
            return $"{ip >> 24}.{(ip >> 16) & 255}.{(ip >> 8) & 255}.{ip & 255}";
        }
    }
}
