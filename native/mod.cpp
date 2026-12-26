#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <strsafe.h>
#pragma comment(lib, "advapi32.lib")

using Throttle = DWORD (WINAPI *)(DWORD);

static bool User(HANDLE process, TOKEN_USER* user, DWORD size) {
    HANDLE token;
    if (!OpenProcessToken(process, TOKEN_QUERY, &token)) return false;
    DWORD count;
    BOOL ok = GetTokenInformation(token, TokenUser, user, size, &count);
    CloseHandle(token);
    return ok != FALSE;
}

// Authenticate the peer reported by the kernel. Hold its process handle until
// disconnect and require the adjacent executable, same user and logon session.
static HANDLE Companion(HANDLE pipe, const wchar_t* app) {
    ULONG pid, session, ours;
    if (!GetNamedPipeClientProcessId(pipe, &pid) ||
        !GetNamedPipeClientSessionId(pipe, &session) ||
        !ProcessIdToSessionId(GetCurrentProcessId(), &ours) || session != ours) return nullptr;
    HANDLE peer = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, FALSE, pid);
    if (!peer) return nullptr;
    wchar_t image[2112];
    DWORD size = ARRAYSIZE(image);
    struct Identity { TOKEN_USER user; BYTE sid[SECURITY_MAX_SID_SIZE]; } a{}, b{};
    if (QueryFullProcessImageNameW(peer, 0, image, &size) &&
        CompareStringOrdinal(image, -1, app, -1, TRUE) == CSTR_EQUAL &&
        User(peer, &a.user, sizeof(a)) && User(GetCurrentProcess(), &b.user, sizeof(b)) &&
        EqualSid(a.user.User.Sid, b.user.User.Sid)) return peer;
    CloseHandle(peer);
    return nullptr;
}

static bool Receive(HANDLE pipe, DWORD& command) {
    DWORD count;
    for (DWORD pos = 0; pos < sizeof(command); pos += count) {
        if (!ReadFile(pipe, reinterpret_cast<BYTE*>(&command) + pos,
                      sizeof(command) - pos, &count, nullptr) || !count) return false;
    }
    return true;
}

// VODKA 0.9.2 pins loaded mods until process exit. No work on a game thread.
static DWORD WINAPI Start(void* self) {
    wchar_t dir[2048], app[2112], cmd[2240], pipeName[96];
    DWORD len = GetModuleFileNameW((HMODULE)self, dir, ARRAYSIZE(dir));
    if (!len || len >= ARRAYSIZE(dir)) return 1;
    while (len && dir[len-1] != L'\\') --len;
    if (!len) return 1;
    dir[len] = 0;
    DWORD pid = GetCurrentProcessId();
    if (FAILED(StringCchPrintfW(app, ARRAYSIZE(app), L"%sJHDynamicControls\\Controls.exe", dir)) ||
        FAILED(StringCchPrintfW(cmd, ARRAYSIZE(cmd), L"\"%s\" --host %lu", app, pid)) ||
        FAILED(StringCchPrintfW(pipeName, ARRAYSIZE(pipeName), L"\\\\.\\pipe\\JH.DC.1.%lu", pid))) return 1;

    HANDLE channel = CreateNamedPipeW(pipeName, PIPE_ACCESS_DUPLEX | FILE_FLAG_FIRST_PIPE_INSTANCE,
        PIPE_TYPE_BYTE | PIPE_WAIT | PIPE_REJECT_REMOTE_CLIENTS, 1, 64, 64, 0, nullptr);
    if (channel == INVALID_HANDLE_VALUE) return 1;
    wchar_t flag[4] = {};
    BYTE enabled = !(GetEnvironmentVariableW(L"LARP_MNK", flag, ARRAYSIZE(flag)) == 1 && flag[0] == L'0');
    STARTUPINFOW startup = {sizeof(startup)};
    startup.dwFlags = STARTF_USESHOWWINDOW;
    startup.wShowWindow = SW_SHOWNOACTIVATE;
    PROCESS_INFORMATION process{};
    if (CreateProcessW(app, cmd, nullptr, nullptr, FALSE, CREATE_DEFAULT_ERROR_MODE,
                       nullptr, nullptr, &startup, &process)) {
        CloseHandle(process.hThread);
        CloseHandle(process.hProcess);
    }
    HMODULE core = GetModuleHandleW(nullptr);
    auto update = reinterpret_cast<Throttle>(GetProcAddress(core, "JH_HalfThrottle_v2"));
    const bool reversible = update != nullptr;
    if (!update) update = reinterpret_cast<Throttle>(GetProcAddress(core, "JH_HalfThrottle_v1"));
    BYTE capabilities = enabled | (reversible ? 0x60 : update ? 0x40 : 0);
    for (;;) {
        if (!ConnectNamedPipe(channel, nullptr)) {
            DWORD error = GetLastError();
            if (error == ERROR_NO_DATA) { DisconnectNamedPipe(channel); continue; }
            if (error != ERROR_PIPE_CONNECTED) break;
        }
        HANDLE peer = Companion(channel, app);
        DWORD n;
        if (peer && WriteFile(channel, &capabilities, 1, &n, nullptr) && n == 1) {
            if (!update) {
                BYTE discarded;
                ReadFile(channel, &discarded, 1, &n, nullptr);
            } else {
                DWORD frame;
                while (Receive(channel, frame) && WaitForSingleObject(peer, 0) == WAIT_TIMEOUT) {
                    if (frame && HIWORD(frame) != 0x4841 && !(reversible && HIWORD(frame) == 0x4842)) break;
                    WORD result = LOWORD(update(enabled ? frame : 0));
                    if (!WriteFile(channel, &result, sizeof(result), &n, nullptr) || n != sizeof(result)) break;
                }
                update(0);
            }
        }
        if (peer) CloseHandle(peer);
        DisconnectNamedPipe(channel);
    }
    CloseHandle(channel);
    return 0;
}

BOOL WINAPI DllMain(HINSTANCE module, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        HANDLE worker = CreateThread(nullptr, 0, Start, module, 0, nullptr);
        if (worker) CloseHandle(worker);
    }
    return TRUE;
}
