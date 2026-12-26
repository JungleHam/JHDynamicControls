// Stand-in for LoadLibraryW in the verified native loader. Never runs a title.
#include <windows.h>
#ifdef TEST_THROTTLE
// IPC fixture only. Actual pressure tests live in larp-hle.
extern "C" __declspec(dllexport) DWORD WINAPI JH_HalfThrottle_v1(DWORD message) {
    if (message == 0) {
        HANDLE event = OpenEventW(EVENT_MODIFY_STATE, FALSE, L"Local\\JH.DC.TestReset");
        if (event) { SetEvent(event); CloseHandle(event); }
        return 0;
    }
    return message == 0x48413250 ? 0x32c2 : 3;
}
extern "C" __declspec(dllexport) DWORD WINAPI JH_HalfThrottle_v2(DWORD message) {
    return message == 0x484232a4 ? 0x64c1 : JH_HalfThrottle_v1(message);
}
#endif
int wmain() {
    if (!LoadLibraryW(L"mods\\JHDynamicControls.dll")) return 2;
    Sleep(180000);
}
