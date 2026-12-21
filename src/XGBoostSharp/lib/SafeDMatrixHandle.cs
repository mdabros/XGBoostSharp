using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

// See: https://learn.microsoft.com/en-us/dotnet/standard/native-interop/best-practices
// See: https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/unmanaged
sealed class SafeDMatrixHandle : SafeHandle
{
    public SafeDMatrixHandle() : base(IntPtr.Zero, true) { }

    public override bool IsInvalid => handle == IntPtr.Zero;

    protected override bool ReleaseHandle() => NativeMethods.XGDMatrixFree(handle) == 0;
}
