#pragma once

extern const GUID PhoneBoxPcmInterface;
extern const GUID PhoneBoxPcmPropertySet;

void PhoneBoxInitializePcm();
void PhoneBoxReadPcm(_Out_writes_bytes_(length) void* destination, ULONG length);
NTSTATUS PhoneBoxSetPcm(_In_ PPCPROPERTY_REQUEST request);
