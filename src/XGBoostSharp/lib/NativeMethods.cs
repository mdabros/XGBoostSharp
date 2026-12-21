using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

// Relevant links XGBoost:
// https://github.com/dmlc/xgboost/blob/7a6121669097745f57b8aaad1dd3a162fef96612/jvm-packages/xgboost4j/src/main/java/ml/dmlc/xgboost4j/java/XGBoostJNI.java#L105
// https://github.com/dmlc/xgboost/blob/7a6121669097745f57b8aaad1dd3a162fef96612/src/c_api/c_api.cc#L895
// https://xgboost.readthedocs.io/en/stable/tutorials/c_api_tutorial.html
// https://xgboost.readthedocs.io/en/stable/dev/c__api_8h.html

// Relevant links for cross-platform DllImport:
// https://docs.microsoft.com/en-us/dotnet/standard/native-interop/pinvoke
// https://docs.microsoft.com/en-us/dotnet/standard/native-interop/best-practices
// https://github.com/dotnet/runtime/issues/8295
// https://github.com/MonoGame/MonoGame/issues/5339#issuecomment-353751447
// https://github.com/dotnet/coreclr/pull/19373
// https://learn.microsoft.com/en-us/samples/dotnet/samples/dllmap-demo/
// https://learn.microsoft.com/en-us/dotnet/standard/native-interop/native-library-loading

public static class NativeMethods
{
    // We can use `xgboost` as dll name for all platforms since .NET handles the
    // platform-specific naming and file extension (e.g., .dll, .so, .dylib)
    // when searching for the dll.
    // See https://learn.microsoft.com/en-us/dotnet/standard/native-interop/native-library-loading.
    const string XGBoostNtvDllName = "xgboost";

    [DllImport(XGBoostNtvDllName, EntryPoint = nameof(XGBGetLastError))]
    static extern IntPtr GetLastErrorPointer();

    /// <summary>Copies the last error message from XGBoost-owned storage.</summary>
    public static string XGBGetLastError() => Marshal.PtrToStringAnsi(GetLastErrorPointer());

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGDMatrixCreateFromMat(
        float[] data, ulong nrow, ulong ncol,
        float missing, out IntPtr handle);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGDMatrixFree(IntPtr handle);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixNumRow(IntPtr handle, out ulong rowCount);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGDMatrixGetFloatInfo(
        IntPtr handle, string field,
        out ulong len, out IntPtr result);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGDMatrixSetFloatInfo(
        IntPtr handle, string field,
        float[] array, ulong len);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGDMatrixSetStrFeatureInfo(
        IntPtr handle, string field,
        string[] values, ulong len);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGDMatrixGetStrFeatureInfo(
        IntPtr handle, string field,
        out ulong len, out IntPtr result);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterCreate(
        IntPtr[] dmats,
        ulong len, out IntPtr handle);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterFree(IntPtr handle);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterSetParam(
        IntPtr handle, string name, string val);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterUpdateOneIter(
        IntPtr bHandle, int iter, IntPtr dHandle);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterPredictFromDMatrix(
        IntPtr handle, IntPtr dmat, byte[] jsonConfig,
        out IntPtr outShape, out ulong outDim, out IntPtr outResult);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterSaveModel(
        IntPtr bHandle, string fileName);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterLoadModel(
        IntPtr bHandle, string fileName);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterLoadModel(
        SafeBoosterHandle bHandle, string fileName);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterLoadModelFromBuffer(
        IntPtr bHandle, IntPtr buffer, int length);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterLoadModelFromBuffer(
        SafeBoosterHandle bHandle, SafeBufferHandle buffer, ulong length);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterSaveModelToBuffer(
        IntPtr bHandle, byte[] jsonConfig, out ulong outLen, out IntPtr outDptr);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGDMatrixCreateFromURI(
        byte[] config, out IntPtr dMatrixHandle);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterDumpModel(
        IntPtr handle, string fmap,
        int with_stats, out ulong out_len,
        out IntPtr dumpStr);

    [DllImport(XGBoostNtvDllName)]
    public static extern int XGBoosterFeatureScore(
        IntPtr handle,
        string config,
        out ulong out_n_features,
        out IntPtr out_features,
        out ulong out_dim,
        out IntPtr out_shape,
        out IntPtr out_scores);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGDMatrixSliceDMatrix(
        IntPtr handle, int[] idxset, ulong len, out IntPtr ret);

    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterEvalOneIter(
        IntPtr handle, int iter,
        IntPtr[] dmats, string[] evnames, ulong len,
        out IntPtr out_str);
}
