using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

static partial class NativeMethods
{
    [DllImport(XGBoostNtvDllName)]
    internal static extern int XGBoosterPredictFromDMatrix(
        SafeBoosterHandle handle, SafeDMatrixHandle dmat, byte[] jsonConfig,
        out IntPtr outShape, out ulong outDim, out IntPtr outResult);
}
