using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

// https://github.com/dmlc/xgboost/blob/v3.5.0/include/xgboost/c_api.h
// Owned resources use SafeHandle. Output buffers are borrowed and must be copied before the next call.
static partial class NativeMethods
{
    // We can use `xgboost` as dll name for all platforms since .NET handles the
    // platform-specific naming and file extension (e.g., .dll, .so, .dylib)
    // when searching for the dll.
    // See https://learn.microsoft.com/en-us/dotnet/standard/native-interop/native-library-loading.
    const string XGBoostNtvDllName = "xgboost";

    [DllImport(XGBoostNtvDllName)]
    internal static extern void XGBoostVersion(out int major, out int minor, out int patch);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBuildInfo(out IntPtr result);

    [DllImport(XGBoostNtvDllName)]
    internal static extern IntPtr XGBGetLastError();
}
