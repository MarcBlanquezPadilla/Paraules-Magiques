using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

public static class NetworkUtils
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string IpToCode(string ip)
    {
        if (!IPAddress.TryParse(ip, out IPAddress address) || address.AddressFamily != AddressFamily.InterNetwork) return ip;
        byte[] b = address.GetAddressBytes();
        if (b[0] == 192 && b[1] == 168) return Encode((uint)(b[2] << 8 | b[3]), 4);
        return Encode((uint)b[0] << 24 | (uint)b[1] << 16 | (uint)b[2] << 8 | b[3], 7);
    }

    public static bool TryResolveJoin(string text, out string ip)
    {
        ip = null;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();

        if (text.Split('.').Length == 4 && IPAddress.TryParse(text, out IPAddress parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
        {
            ip = text;
            return true;
        }

        string code = text.ToUpperInvariant().Replace("-", "").Replace(" ", "");
        if (code.Length != 4 && code.Length != 7) return false;

        ulong value = 0;
        foreach (char c in code)
        {
            int digit = CodeAlphabet.IndexOf(c);
            if (digit < 0) return false;
            value = value * 32 + (ulong)digit;
        }

        if (code.Length == 4)
        {
            if (value > 0xFFFF) return false;
            ip = "192.168." + (value >> 8) + "." + (value & 0xFF);
        }
        else
        {
            if (value > 0xFFFFFFFF) return false;
            ip = (value >> 24) + "." + (value >> 16 & 0xFF) + "." + (value >> 8 & 0xFF) + "." + (value & 0xFF);
        }
        return true;
    }

    private static string Encode(uint value, int length)
    {
        char[] chars = new char[length];
        for (int i = length - 1; i >= 0; i--)
        {
            chars[i] = CodeAlphabet[(int)(value % 32)];
            value /= 32;
        }
        return new string(chars);
    }

    public static string GetLocalIPAddress()
    {
        string candidateIP = "";

        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus == OperationalStatus.Up &&
                    ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                {
                    string name = ni.Name.ToLower();

                    if (name.Contains("p2p") || name.Contains("tun") || name.Contains("dummy") || name.Contains("vbox"))
                        continue;

                    foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ipStr = ip.Address.ToString();

                            if (ipStr.StartsWith("192.168."))
                            {
                                return ipStr;
                            }

                            candidateIP = ipStr;
                        }
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[NetworkUtils] Error leyendo IP: {e.Message}");
        }

        if (!string.IsNullOrEmpty(candidateIP))
            return candidateIP;

        return "127.0.0.1";
    }
}