using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

// See: https://learn.microsoft.com/en-us/dotnet/standard/native-interop/best-practices
// See: https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/unmanaged
sealed class SafeBoosterHandle : SafeHandle
{
    public SafeBoosterHandle() : base(IntPtr.Zero, true) { }

    public override bool IsInvalid => handle == IntPtr.Zero;

    protected override bool ReleaseHandle() => NativeMethods.XGBoosterFree(handle) == 0;
}
