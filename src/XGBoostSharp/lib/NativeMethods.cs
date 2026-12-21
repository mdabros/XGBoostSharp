using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

// https://github.com/dmlc/xgboost/blob/v3.5.0/include/xgboost/c_api.h
// Owned resources use SafeHandle. Output buffers are borrowed and must be copied before the next call.
static class NativeMethods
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

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixCreateFromMat(
        float[] data, ulong nrow, ulong ncol,
        float missing, out SafeDMatrixHandle handle);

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
    internal static extern int XGBoosterUpdateOneIter(
        SafeBoosterHandle bHandle, int iter, SafeDMatrixHandle dHandle);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterPredictFromDMatrix(
        SafeBoosterHandle handle, SafeDMatrixHandle dmat, byte[] jsonConfig,
        out IntPtr outShape, out ulong outDim, out IntPtr outResult);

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
    internal static extern int XGDMatrixCreateFromURI(
        byte[] config, out SafeDMatrixHandle dMatrixHandle);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterDumpModel(
        SafeBoosterHandle handle, byte[] fmap, int with_stats, out ulong out_len, out IntPtr dumpStr);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterFeatureScore(
        SafeBoosterHandle handle, byte[] config, out ulong out_n_features, out IntPtr out_features,
        out ulong out_dim, out IntPtr out_shape, out IntPtr out_scores);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixSliceDMatrix(
        SafeDMatrixHandle handle, int[] idxset, ulong len, out SafeDMatrixHandle ret);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterEvalOneIter(
        SafeBoosterHandle handle, int iter,
        IntPtr[] dmats, IntPtr[] evnames, ulong len,
        out IntPtr out_str);
}
