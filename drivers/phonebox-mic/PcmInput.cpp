#include <sysvad.h>
#include "PhoneBoxPcmInput.h"

const GUID PhoneBoxPcmInterface = {0x19339879, 0x3928, 0x44dc, {0xa4, 0x28, 0x51, 0xf3, 0x52, 0x04, 0x3e, 0x20}};
const GUID PhoneBoxPcmPropertySet = {0x9eaedf97, 0xe843, 0x4040, {0xa1, 0x6a, 0x15, 0x85, 0xa2, 0xcd, 0x2c, 0x1d}};

namespace
{
    constexpr ULONG FrameBytes = 1920; // 20 ms, 48 kHz, S16LE mono.
    constexpr ULONG Capacity = FrameBytes * 3;
    constexpr ULONGLONG Expiry = 100 * 10000; // KeQueryInterruptTime usa unidades de 100 ns.
    KSPIN_LOCK pcmLock;
    UCHAR pcm[Capacity];
    ULONG first, count;
    ULONGLONG lastWrite;

    void Clear()
    {
        first = count = 0;
        lastWrite = 0;
    }

    void Expire(ULONGLONG now)
    {
        if (now - lastWrite >= Expiry)
            Clear();
    }
}

void PhoneBoxInitializePcm()
{
    KeInitializeSpinLock(&pcmLock);
    Clear();
}

NTSTATUS PhoneBoxSetPcm(PPCPROPERTY_REQUEST request)
{
    if ((request->Verb & KSPROPERTY_TYPE_SET) == 0)
        return STATUS_INVALID_DEVICE_REQUEST;
    if (request->Value == nullptr || request->InstanceSize != 0)
        return STATUS_INVALID_PARAMETER;
    const ULONG command = request->PropertyItem->Id;
    if ((command == 0 && request->ValueSize != FrameBytes) ||
        (command == 1 && request->ValueSize != sizeof(ULONG)) || command > 1)
        return STATUS_INVALID_BUFFER_SIZE;

    // PortCls entrega el búfer de la propiedad. No se conserva el puntero del solicitante.
    KIRQL oldIrql;
    KeAcquireSpinLock(&pcmLock, &oldIrql);
    if (command == 1)
        Clear();
    else
    {
        const auto now = KeQueryInterruptTime();
        Expire(now);
        const ULONG skipped = count > Capacity - FrameBytes ? count - (Capacity - FrameBytes) : 0;
        first = (first + skipped) % Capacity;
        count -= skipped;
        const ULONG write = (first + count) % Capacity;
        const ULONG firstPart = min(FrameBytes, Capacity - write);
        const auto source = static_cast<const UCHAR*>(request->Value);
        RtlCopyMemory(pcm + write, source, firstPart);
        RtlCopyMemory(pcm, source + firstPart, FrameBytes - firstPart);
        count += FrameBytes;
        lastWrite = now;
    }
    KeReleaseSpinLock(&pcmLock, oldIrql);
    return STATUS_SUCCESS;
}

void PhoneBoxReadPcm(void* destination, ULONG length)
{
    auto target = static_cast<UCHAR*>(destination);
    KIRQL oldIrql;
    KeAcquireSpinLock(&pcmLock, &oldIrql);
    Expire(KeQueryInterruptTime());
    const ULONG available = min(length, count);
    const ULONG firstPart = min(available, Capacity - first);
    RtlCopyMemory(target, pcm + first, firstPart);
    RtlCopyMemory(target + firstPart, pcm, available - firstPart);
    first = (first + available) % Capacity;
    count -= available;
    KeReleaseSpinLock(&pcmLock, oldIrql);
    RtlZeroMemory(target + available, length - available);
}
