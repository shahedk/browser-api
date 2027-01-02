using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace Browser.Core
{
    public static class UrlValidator
    {
        /// <summary>
        /// Returns the normalized url, or throws if it must not be opened.
        /// This gives a clear error for the requested url. <see cref="PublicNetworkProxy"/> checks
        /// every connection, including redirects and requests made by the page.
        /// </summary>
        public static string Validate(string url, bool allowPrivateNetworks)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException("Url must be an absolute http or https address.");
            }

            if (!allowPrivateNetworks && Dns.GetHostAddresses(uri.DnsSafeHost).Any(IsPrivate))
            {
                throw new ArgumentException("Url points to a private network address, which is not allowed.");
            }

            return uri.AbsoluteUri;
        }

        public static bool IsPrivate(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }

            var b = address.GetAddressBytes();

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                return b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224
                       || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
                       || (b[0] == 169 && b[1] == 254)
                       || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                       || (b[0] == 192 && b[1] == 168)
                       || (b[0] == 192 && b[1] == 0 && b[2] == 0)
                       || (b[0] == 198 && (b[1] == 18 || b[1] == 19));
            }

            // NAT64 (64:ff9b::/96) and 6to4 (2002::/16) addresses contain the IPv4 address they lead to
            if (b.AsSpan(0, 12).SequenceEqual(new byte[] { 0, 0x64, 0xff, 0x9b, 0, 0, 0, 0, 0, 0, 0, 0 }))
            {
                return IsPrivate(new IPAddress(b.AsSpan(12, 4)));
            }

            if (b[0] == 0x20 && b[1] == 0x02)
            {
                return IsPrivate(new IPAddress(b.AsSpan(2, 4)));
            }

            return IPAddress.IsLoopback(address)
                   || address.Equals(IPAddress.IPv6Any)
                   || address.IsIPv6LinkLocal
                   || address.IsIPv6SiteLocal
                   || address.IsIPv6Multicast
                   || address.IsIPv6UniqueLocal;
        }
    }
}
