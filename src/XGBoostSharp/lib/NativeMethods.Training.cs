using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

static partial class NativeMethods
{
    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterUpdateOneIter(
        SafeBoosterHandle bHandle, int iter, SafeDMatrixHandle dHandle);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterEvalOneIter(
        SafeBoosterHandle handle, int iter,
        IntPtr[] dmats, IntPtr[] evnames, ulong len,
        out IntPtr out_str);
}
