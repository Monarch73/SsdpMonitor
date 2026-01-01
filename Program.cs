using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

class Program
{
    static async Task Main(string[] args)
    {
        var networkInterfaceIndex = -1;
        if (args.Length > 0 && int.TryParse(args[0], out var index))
        {
            networkInterfaceIndex = index;
        }

        var networkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
        if (networkInterfaceIndex == -1 || networkInterfaceIndex >= networkInterfaces.Length)
        {
            Console.WriteLine("Please select a network interface by its index:");
            for (var i = 0; i < networkInterfaces.Length; i++)
            {
                Console.WriteLine($"{i}: {networkInterfaces[i].Name} ({networkInterfaces[i].Description})");
            }
            return;
        }

        var selectedInterface = networkInterfaces[networkInterfaceIndex];
        var ipAddress = GetInterfaceIpAddress(selectedInterface, AddressFamily.InterNetwork);

        if (ipAddress == null)
        {
            Console.WriteLine("Selected network interface does not have an IPv4 address.");
            return;
        }

        Console.WriteLine($"Using network interface: {selectedInterface.Name} ({ipAddress})");

        var devices = await DiscoverSsdpDevices(ipAddress);

        Console.WriteLine("\nDiscovered devices:");
        foreach (var device in devices)
        {
            Console.WriteLine($"- {device}");
        }
    }

    private static IPAddress? GetInterfaceIpAddress(NetworkInterface networkInterface, AddressFamily addressFamily)
    {
        foreach (var unicastAddress in networkInterface.GetIPProperties().UnicastAddresses)
        {
            if (unicastAddress.Address.AddressFamily == addressFamily)
            {
                return unicastAddress.Address;
            }
        }
        return null;
    }

    private static async Task<IEnumerable<string>> DiscoverSsdpDevices(IPAddress localIpAddress)
    {
        var discoveredDevices = new HashSet<string>();
        var ssdpMulticastEndpoint = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
        var localEndpoint = new IPEndPoint(localIpAddress, 0);

        using (var udpClient = new UdpClient(localEndpoint))
        {
            udpClient.JoinMulticastGroup(ssdpMulticastEndpoint.Address);

            var searchRequest = "M-SEARCH * HTTP/1.1\r\n" +
                                "HOST: 239.255.255.250:1900\r\n" +
                                "MAN: \"ssdp:discover\"\r\n" +
                                "MX: 2\r\n" +
                                "ST: ssdp:all\r\n\r\n";
            var searchRequestBytes = Encoding.UTF8.GetBytes(searchRequest);

            await udpClient.SendAsync(searchRequestBytes, searchRequestBytes.Length, ssdpMulticastEndpoint);

            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var token = cts.Token;

            while (!token.IsCancellationRequested)
            {
                try
                {
                    var receiveTask = udpClient.ReceiveAsync();
                    if (await Task.WhenAny(receiveTask, Task.Delay(-1, token)) == receiveTask)
                    {
                        var result = await receiveTask;
                        var response = Encoding.UTF8.GetString(result.Buffer);
                        string? deviceName = await ParseSsdpResponse(response);
                        if (!string.IsNullOrEmpty(deviceName))
                        {
                            discoveredDevices.Add(deviceName);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception)
                {
                    // Ignore other exceptions
                }
            }
        }

        return discoveredDevices;
    }

    private static async Task<string?> ParseSsdpResponse(string response)
    {
        var lines = response.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
        string? location = null;
        foreach (var line in lines)
        {
            if (line.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase))
            {
                location = line.Substring("LOCATION:".Length).Trim();
                break;
            }
        }

        if (location != null)
        {
            try
            {
                using (var client = new HttpClient())
                {
                    var description = await client.GetStringAsync(location);
                    var deviceName = ParseDeviceNameFromDescription(description);
                    return deviceName;
                }
            }
            catch (Exception)
            {
                // Ignore devices that we cannot get a description from
            }
        }

        return null;
    }

    private static string? ParseDeviceNameFromDescription(string description)
    {
        try
        {
            var doc = XDocument.Parse(description);
            XNamespace ns = "urn:schemas-upnp-org:device-1-0";
            var friendlyNameElement = doc.Descendants(ns + "friendlyName").FirstOrDefault();
            return friendlyNameElement?.Value;
        }
        catch (Exception)
        {
            // Ignore parsing errors
            return null;
        }
    }
}