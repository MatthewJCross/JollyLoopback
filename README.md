# JollyLoopback

**A lightweight native C++ UDP communications library for cable-free, local application testing and simulation.**

JollyLoopback allows applications to communicate using their existing logical IPv4 addresses without requiring a physical Ethernet connection, crossover cable or virtual network adapter. It is particularly useful for equipment simulators, industrial control software, demonstration environments and development systems where several communicating applications run on the same PC.

The solution includes a native Windows DLL and a WPF .NET 10 communications tester.

## Features

- Physical and virtual UDP communications modes.
- Transparent logical IP address translation through the library API.
- Original UDP payloads and port numbers preserved.
- Real Winsock UDP sockets, including communication between separate processes.
- Non-blocking socket operations and thread-safe socket management.
- Native C-compatible exports for C++ and C# integration.
- Independent host and six client test windows.
- Manual messages, automatic random English sentences and client responses.
- Configurable transmission interval, packet counters and timestamped logs.
- No administrator privileges, UAC prompts, driver installation or network configuration changes required for virtual operation.

## How it works

In physical mode, the DLL uses the supplied IPv4 addresses directly. In virtual mode, it maps the logical subnet `192.168.2.x` onto the Windows loopback subnet `127.2.0.x`.

```mermaid
flowchart LR
    H[Host application] <--> A[JollyLoopback DLL]
    A <--> W[Windows UDP loopback]
    W <--> B[JollyLoopback DLL]
    B <--> C[Client application]
```

| Endpoint | Logical IP | Actual virtual IP |
|---|---|---|
| Host | 192.168.2.251 | 127.2.0.251 |
| Client 1 | 192.168.2.1 | 127.2.0.1 |
| Client 2 | 192.168.2.2 | 127.2.0.2 |
| Client 3 | 192.168.2.3 | 127.2.0.3 |
| Client 4 | 192.168.2.4 | 127.2.0.4 |
| Client 5 | 192.168.2.5 | 127.2.0.5 |
| Client 6 | 192.168.2.6 | 127.2.0.6 |

The final IP octet is preserved. Incoming sender addresses are translated back to their logical equivalents before being returned to the application. The DLL does not add headers or modify the datagram contents.

Virtual communications remain local to the computer and do not require the logical IP addresses to be configured on any network adapter.

| Feature | Physical mode | Virtual mode |
|---|---|---|
| Standard Winsock UDP | Yes | Yes |
| Configured logical IP addresses | Required | Not required |
| Physical network for external equipment | Required | Not used |
| Separate local processes | Supported | Supported |
| External equipment communication | Supported | Not supported |

## Requirements

- Windows with IPv4 loopback support for the mapped addresses.
- Visual Studio 2026 with Desktop development with C++ and .NET desktop development workloads.
- MSVC v145 toolset and Windows SDK.
- .NET 10 SDK for the WPF tester.

No WDK, VMware, Hyper-V, KM-TEST adapter or third-party networking library is required.

## Build and run

1. Open `JollyLoopback.sln` in Visual Studio 2026.
2. Select `Release | x64` (or Debug x64).
3. Build the solution and set `Tester` as the startup project.
4. Run the tester as a normal user. The native DLL is copied alongside the tester executable.

## UDP communications tester

The main window acts as a control centre for selecting the operating mode, UDP port and active endpoints. Each endpoint has an independent window with its own message log, counters and manual transmission controls.

### Virtual network test

1. Select **Virtual mode** and UDP port `55000`.
2. Select **All endpoints** and click **Start endpoints**.
3. Disconnect the Ethernet cable if connected.
4. Enable automatic replies on the clients.
5. Click **Host → all clients** to send a request to each client.
6. Check the host and client logs for received requests and acknowledgements.
7. Use **All clients → host** to test traffic in the opposite direction.

### Automatic traffic

Enable **Automatic UDP traffic** in the host window. Select a transmission interval between 50 and 60,000 milliseconds and choose all clients or a random client. The host generates English sentences and clients with automatic replies enabled return independently generated sentences. Request IDs associate replies with requests; acknowledgements do not generate further automatic replies.

Uncheck automatic traffic to stop the generator without closing sockets. Closing an endpoint window hides it; the control centre can restore and arrange the windows. Stop endpoints before changing the mode or port.

### Separate-process testing

Launch two instances of the tester. Select Host only in the first and Client 1 only in the second. Use the same mode and port in both. Start the endpoints and exchange messages. Only active clients can reply. A second bind to the same address and port is deliberately rejected.

## Native DLL integration

Include `Native/JollyLoopback.h` and link against the generated import library, or load the DLL exports dynamically. Match the DLL architecture to the calling process (the supplied solution targets x64).

| Function | Purpose |
|---|---|
| `JollyOpen` | Create and bind a non-blocking UDP socket. |
| `JollySendTo` | Send a datagram to a destination IP and port. |
| `JollyRecvFrom` | Receive a datagram and its sender IP and port. |
| `JollyClose` | Close and unregister a socket. |

All functions return zero on success or a Winsock error code. IP addresses are host-order 32-bit integers; socket handles are pointer-sized.

### C++ example

```cpp
#include "JollyLoopback.h"

int main()
{
    uintptr_t handle{};
    int result = JollyOpen(0xC0A802FBu, 55000, 1, &handle);

    if (result != 0)
        return result;

    const char message[] = "Hello from the host";

    result = JollySendTo(handle, 0xC0A80201u, 55000,
                         message, sizeof(message) - 1);

    int closeResult = JollyClose(handle);

    return result != 0 ? result : closeResult;
}
```

The example sends from `192.168.2.251` to `192.168.2.1` in virtual mode. Start the receiving client first. A successful send does not guarantee receipt.

For receiving, call `JollyRecvFrom` with a suitably sized buffer. Error `10035` (`WSAEWOULDBLOCK`) means no packet is currently available; poll again later without busy-spinning. Stop callers before closing their handles and keep the DLL loaded for the process lifetime.

### C# integration

The tester's `Interop/Native.cs` contains the P/Invoke declarations and demonstrates how to call the DLL from managed code. Both ends of a virtual communication link must use the library or implement the same address mapping.

## Project structure

```text
JollyLoopback/
├── JollyLoopback.sln
├── Native/
│   ├── JollyLoopback.cpp
│   ├── JollyLoopback.h
│   ├── JollyLoopback.def
│   └── JollyLoopback.vcxproj
├── Tester/
│   ├── Models/Endpoint.cs
│   ├── Interop/Native.cs
│   ├── MainWindow.xaml
│   ├── MainWindow.xaml.cs
│   ├── EndpointWindow.xaml
│   ├── EndpointWindow.xaml.cs
│   ├── SentenceGenerator.cs
│   ├── App.xaml
│   ├── App.xaml.cs
│   └── Tester.csproj
└── README.md
```

## Troubleshooting

| Error | Possible cause / action |
|---|---|
| 10013 | Port reserved or occupied. Try port 55000 or another available port. |
| 10048 | Address and port already in use. Stop duplicate endpoints. |
| 10049 | Address unavailable. Check mode and local address support. |
| 10035 | Normal non-blocking receive result when no data is waiting. |
| Missing `mutex` header | Check MSVC v145 installation and C++ include paths. |
| DLL load failure | Check DLL location and matching process architecture. |

UDP port 4500 is commonly used by Windows IPsec services. The tester defaults to 55000 to avoid this conflict, but any selected port must be available on the target PC.

## Current limitations

- Virtual mode supports unicast addresses in `192.168.2.1–254` only; wildcard binds, broadcast and multicast are not supported in this mode.
- Port numbers are not translated.
- The DLL does not intercept ordinary Winsock calls or create a system-wide virtual network interface.
- UDP is connectionless and does not guarantee delivery, ordering or uniqueness. Packet counters are not packet-loss measurements.
- The native library supports binary UDP payloads up to 65,507 bytes; the tester uses UTF-8 text.
- Local traffic is not authenticated or encrypted by the library.
- The current implementation uses a global mutex and process-lifetime Winsock initialisation.

## Future development

- Configurable logical subnet and port mapping.
- Integration with existing application communications layers and equipment simulators.
- Win32 builds for legacy applications.
- Explicit Winsock shutdown and improved error reporting.
- Latency, throughput and packet-loss measurements.

## Author

MJC — Jolly Software
