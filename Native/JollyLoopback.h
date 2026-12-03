#pragma once
#include <stdint.h>

#ifdef JOLLY_BUILD
#define JL __declspec(dllexport)
#else
#define JL __declspec(dllimport)
#endif

#ifdef __cplusplus
extern "C" 
{
#endif
	// IPv4 addresses are host-order integers, e.g. 0xC0A802FB.
	// Returns zero on success, otherwise a Winsock error code.
	JL int JollyOpen(uint32_t ip, uint16_t port, int virtualMode, uintptr_t* handle);
	JL int JollySendTo(uintptr_t handle, uint32_t ip, uint16_t port, const void* data, int length);
	JL int JollyRecvFrom(uintptr_t handle, void* data, int capacity, int* length, uint32_t* ip, uint16_t* port);
	JL int JollyClose(uintptr_t handle);
#ifdef __cplusplus
}
#endif
