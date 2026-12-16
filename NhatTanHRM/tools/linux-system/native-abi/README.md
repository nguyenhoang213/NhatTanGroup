# Linux ISUP native ABI test

This is an offline test helper, not a runtime activation or release gate. It opens no listener and reads/writes no HRM_DB records.

The reference headers used for this test were retrieved from the Linux-conditional vendor header copies at:

- https://github.com/ejeonghun/hikvision_isup/tree/main/include/hikvision
- Official structure/API documentation: https://open.hikvision.com/hardware/v2/接口定义/index.html

Place `HCISUPCMS.h`, `HCISUPAlarm.h` and `HCISUPPublic.h` in `artifacts/isup-linux-probe/linux-reference`. The helper compiles their `__linux__` definitions; it does not redefine the vendor structs.

From WSL, build the helper:

```sh
g++ -std=c++17 -shared -fPIC -pthread \
  -I artifacts/isup-linux-probe/linux-reference \
  tools/linux-system/native-abi/abi_probe.cpp \
  -o artifacts/isup-linux-probe/linux-reference/libisup_abi_probe.so
```

Set `ISUP_LINUX_ABI_PROBE` to the absolute `.so` path when running `NhatTanHRM.Tests.dll --suite linux` on Linux. Publish once with `deployment/ubuntu/Publish-OfflineChecks.ps1`; the shared executable is in `artifacts/linux-production/tests`. The tests compare sizes and every declared field offset for 13 Worker structs, call the actual managed registration/Alarm handlers from native threads, verify ServerInfo output, reject truncated buffers and test the device allowlist. They do not prove a physical device has registered; that requires observing the real device handshake.
