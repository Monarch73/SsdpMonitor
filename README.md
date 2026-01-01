# SSDP Monitor

This is a simple .NET console application to discover SSDP (Simple Service Discovery Protocol) devices on the local network. It is similar to how Alexa discovers new smart devices.

## How to Build

To build the application, you need to have the .NET 10 SDK installed. Then, you can run the following command in the root of the project:

```
dotnet build
```

## How to Run

To run the application, you can use the `dotnet run` command. You need to specify the network interface to use for the discovery. If you don't specify a network interface, the application will list all available network interfaces.

```
dotnet run -- <network-interface-index>
```

For example, to use the network interface with index `4`:

```
dotnet run -- 4
```

## Example Output

```
Using network interface: WLAN (192.168.1.174)

Discovered devices:
- Fritz.Box
- FRITZ!Box 4060
- InternetGatewayDeviceV2 - FRITZ!Box 4060
- Home Assistant Bridge (192.168.1.102)
- FRITZ!Repeater 1200 AX
- Samsung QN85AA 85 TV
- Phillip
```
