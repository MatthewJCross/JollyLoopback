#include <winsock2.h>
#include <ws2tcpip.h>
#include <mutex>
#include <unordered_map>

#define JOLLY_BUILD
#include "JollyLoopback.h"

#pragma comment(lib, "ws2_32.lib")

namespace
{
    // Thread-safe collection of active sockets and their virtual mode state.
    std::mutex gate;
    std::unordered_map<SOCKET, bool> sockets;

    // Initialise Winsock once per DLL instance.
    std::once_flag startup;
    int startupError = 0;

    // Validate logical IP addresses (192.168.2.1 - 192.168.2.254).
    bool logical(uint32_t ip)
    {
        return (ip & 0xffffff00u) == 0xc0a80200u && (ip & 255u) != 0 && (ip & 255u) != 255;
    }

    // Map 192.168.2.x to 127.2.0.x, preserving the original UDP port.
    uint32_t translate(uint32_t ip)
    {
        return 0x7f020000u | (ip & 255u);
    }

    // Construct an IPv4 socket address in network byte order.
    sockaddr_in address(uint32_t ip, uint16_t port)
    {
        sockaddr_in a{};

        a.sin_family = AF_INET;
        a.sin_addr.s_addr = htonl(ip);
        a.sin_port = htons(port);

        return a;
    }
}

// Create and bind a non-blocking UDP socket in physical or virtual mode.
int JollyOpen(uint32_t ip, uint16_t port, int virtualMode, uintptr_t* handle)
{
    if (!handle || !port || (virtualMode && !logical(ip)))
        return WSAEINVAL;

    *handle = INVALID_SOCKET;

    std::call_once(startup, []
        {
            WSADATA data{};
            startupError = WSAStartup(MAKEWORD(2, 2), &data);
        });

    if (startupError)
        return startupError;

    SOCKET s = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);

    if (s == INVALID_SOCKET)
        return WSAGetLastError();

    BOOL exclusive = TRUE;
    u_long nonblocking = 1;

    // Virtual mode uses localhost instead of the physical network adapter.
    auto a = address(virtualMode ? translate(ip) : ip, port);

    if (setsockopt(s, SOL_SOCKET, SO_EXCLUSIVEADDRUSE, reinterpret_cast<const char*>(&exclusive), sizeof(exclusive)) == SOCKET_ERROR || ioctlsocket(s, FIONBIO, &nonblocking) == SOCKET_ERROR || bind(s, reinterpret_cast<sockaddr*>(&a), sizeof(a)) == SOCKET_ERROR)
    {
        int error = WSAGetLastError();
        closesocket(s);
        return error;
    }

    // Register the socket and its operating mode.
    std::lock_guard<std::mutex> lock(gate);

    try
    {
        sockets.emplace(s, virtualMode != 0);
    }
    catch (...)
    {
        closesocket(s);
        return WSAENOBUFS;
    }

    *handle = s;
    return 0;
}

// Send a UDP packet, translating the destination IP in virtual mode.
int JollySendTo(uintptr_t handle, uint32_t ip, uint16_t port, const void* data, int length)
{
    if (!data || length < 0 || length > 65507 || !port)
        return WSAEINVAL;

    std::lock_guard<std::mutex> lock(gate);

    auto it = sockets.find(handle);

    if (it == sockets.end())
        return WSAENOTSOCK;

    if (it->second && !logical(ip))
        return WSAEINVAL;

    // Preserve the original payload and destination port.
    auto a = address(it->second ? translate(ip) : ip, port);
    int n = sendto(handle, static_cast<const char*>(data), length, 0, reinterpret_cast<sockaddr*>(&a), sizeof(a));

    return n == SOCKET_ERROR ? WSAGetLastError() : 0;
}

// Receive a UDP packet and restore its logical source IP in virtual mode.
// Returns WSAEWOULDBLOCK when no packet is available.
int JollyRecvFrom(uintptr_t handle, void* data, int capacity, int* length, uint32_t* ip, uint16_t* port)
{
    if (!data || capacity <= 0 || !length || !ip || !port)
        return WSAEINVAL;

    std::lock_guard<std::mutex> lock(gate);

    auto it = sockets.find(handle);

    if (it == sockets.end())
        return WSAENOTSOCK;

    sockaddr_in a{};
    int size = sizeof(a);

    int n = recvfrom(handle, static_cast<char*>(data), capacity, 0, reinterpret_cast<sockaddr*>(&a), &size);

    if (n == SOCKET_ERROR)
        return WSAGetLastError();

    uint32_t source = ntohl(a.sin_addr.s_addr);

    // Convert the virtual source address back from 127.2.0.x to 192.168.2.x.
    if (it->second)
    {
        if ((source & 0xffffff00u) != 0x7f020000u)
            return WSAEACCES;

        source = 0xc0a80200u | (source & 255u);

        if (!logical(source))
            return WSAEACCES;
    }

    *length = n;
    *ip = source;
    *port = ntohs(a.sin_port);

    return 0;
}

// Unregister and close an active UDP socket.
int JollyClose(uintptr_t handle)
{
    std::lock_guard<std::mutex> lock(gate);

    if (!sockets.erase(handle))
        return WSAENOTSOCK;

    return closesocket(handle) == SOCKET_ERROR ? WSAGetLastError() : 0;
}