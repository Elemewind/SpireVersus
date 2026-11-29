"""Execute the test assembly in an isolated process using the game-supplied .NET runtime."""
import ctypes
import os
import sys
from pathlib import Path

data, mod, test = (Path(argument).resolve() for argument in sys.argv[1:])
with os.add_dll_directory(str(data)):
    core = ctypes.WinDLL(str(data / "coreclr.dll"))
    assemblies = [*data.glob("*.dll"), mod, test]
    settings = {
        "TRUSTED_PLATFORM_ASSEMBLIES": ";".join(map(str, assemblies)),
        "APP_PATHS": f"{test.parent};{data}",
        "NATIVE_DLL_SEARCH_DIRECTORIES": str(data),
    }

    def strings(values):
        return (ctypes.c_char_p * len(settings))(*(value.encode() for value in values))

    host = ctypes.c_void_p()
    domain = ctypes.c_uint()
    status = core.coreclr_initialize(str(test).encode(), b"NativeEffectsTest", len(settings),
                                     strings(settings.keys()), strings(settings.values()),
                                     ctypes.byref(host), ctypes.byref(domain))
    if status:
        raise RuntimeError(f"CoreCLR initialization failed: {status:#x}")
    result = ctypes.c_uint(1)
    status = core.coreclr_execute_assembly(host, domain, 0, None, str(test).encode(), ctypes.byref(result))
    if status:
        raise RuntimeError(f"Managed test execution failed: {status:#x}")
sys.exit(result.value)
