using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

static partial class NativeMethods
{
    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterCreate(
        IntPtr[] dmats,
        ulong len, out SafeBoosterHandle handle);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterFree(IntPtr handle);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterSetParam(
        SafeBoosterHandle handle, byte[] name, byte[] val);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterSaveModel(
        SafeBoosterHandle bHandle, byte[] fileName);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterLoadModel(
        SafeBoosterHandle bHandle, byte[] fileName);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterLoadModelFromBuffer(
        SafeBoosterHandle bHandle, [In] byte[] buffer, ulong length);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterSaveModelToBuffer(
        SafeBoosterHandle bHandle, byte[] jsonConfig, out ulong outLen, out IntPtr outDptr);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterDumpModel(
        SafeBoosterHandle handle, byte[] fmap, int with_stats, out ulong out_len, out IntPtr dumpStr);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterFeatureScore(
        SafeBoosterHandle handle, byte[] config, out ulong out_n_features, out IntPtr out_features,
        out ulong out_dim, out IntPtr out_shape, out IntPtr out_scores);
}
