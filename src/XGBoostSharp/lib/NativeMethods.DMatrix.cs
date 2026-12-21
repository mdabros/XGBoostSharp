using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

static partial class NativeMethods
{
    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixCreateFromMat(
        float[] data, ulong nrow, ulong ncol,
        float missing, out SafeDMatrixHandle handle);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixCreateFromURI(
        byte[] config, out SafeDMatrixHandle dMatrixHandle);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixSliceDMatrix(
        SafeDMatrixHandle handle, int[] idxset, ulong len, out SafeDMatrixHandle ret);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixFree(IntPtr handle);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixNumRow(SafeDMatrixHandle handle, out ulong rowCount);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixGetFloatInfo(
        SafeDMatrixHandle handle, byte[] field, out ulong len, out IntPtr result);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixSetFloatInfo(
        SafeDMatrixHandle handle, byte[] field, float[] array, ulong len);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixSetStrFeatureInfo(
        SafeDMatrixHandle handle, byte[] field, IntPtr[] values, ulong len);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixGetStrFeatureInfo(
        SafeDMatrixHandle handle, byte[] field, out ulong len, out IntPtr result);
}
