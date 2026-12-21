using System;
using System.Runtime.InteropServices;

namespace XGBoostSharp.Lib;

public class DMatrix : IDisposable
{
    readonly SafeDMatrixHandle m_safeDMatrixHandle;
    const float DefaultMissing = float.NaN;

    public IntPtr Handle => m_safeDMatrixHandle.DangerousGetHandle();

    /// <summary>Gets or sets the row-major labels. A non-empty array must have the same number of labels per sample.</summary>
    public float[] Label
    {
        get => GetFloatInfo(Fields.label);
        set
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            ValidateLabelCount(value, GetRowCount(), nameof(value));
            SetFloatInfo(Fields.label, value);
        }
    }

    /// <summary>
    /// Creates a DMatrix from a 2D array of float values with optional labels.
    /// </summary>
    /// <param name="data">A non-empty, rectangular array containing the feature data.</param>
    /// <param name="labels">Optional array of labels corresponding to the data rows. Default is null.</param>
    /// <param name="missing">Value to be treated as missing in the dataset. Default is float.NaN.</param>
    /// <exception cref="DllFailException">Thrown when the native XGBoost library encounters an error during matrix creation.</exception>
    public DMatrix(float[][] data, float[] labels = null, float missing = DefaultMissing)
        : this(Flatten2DArray(data, nameof(data)), labels, missing)
    {
    }

    /// <summary>
    /// Creates a DMatrix from a 2D array of float values with multi-output labels, where each row
    /// of <paramref name="labels"/> contains the target values for one sample.
    /// Feature and label rows must be rectangular, with one label row per sample.
    /// </summary>
    /// <param name="data">The 2D array containing the feature data.</param>
    /// <param name="labels">2D array of labels shaped <c>[n_samples, n_outputs]</c>.</param>
    /// <param name="missing">Value to be treated as missing in the dataset. Default is float.NaN.</param>
    /// <exception cref="DllFailException">Thrown when the native XGBoost library encounters an error during matrix creation.</exception>
    public DMatrix(float[][] data, float[][] labels, float missing = DefaultMissing)
        : this(Flatten2DArray(data, nameof(data)), labels, missing)
    {
    }

    DMatrix((float[] Values, ulong Rows, ulong Columns) data, float[] labels, float missing)
        : this(data.Values, data.Rows, data.Columns, labels, missing)
    {
    }

    DMatrix((float[] Values, ulong Rows, ulong Columns) data, float[][] labels, float missing)
        : this(data.Values, data.Rows, data.Columns, labels, missing)
    {
    }

    /// <summary>
    /// Creates a DMatrix from a 1D array of float values with specified dimensions and optional labels.
    /// </summary>
    /// <param name="data1D">The features in row-major order, with exactly <c>nrows * ncols</c> elements.</param>
    /// <param name="nrows">Number of rows in the matrix.</param>
    /// <param name="ncols">Number of columns in the matrix.</param>
    /// <param name="labels">Optional array of labels corresponding to the data rows. Default is null.</param>
    /// <param name="missing">Value to be treated as missing in the dataset. Default is float.NaN.</param>
    /// <exception cref="DllFailException">Thrown when the native XGBoost library encounters an error during matrix creation.</exception>
    public DMatrix(float[] data1D, ulong nrows, ulong ncols, float[] labels = null, float missing = DefaultMissing)
    {
        if (data1D == null)
        {
            throw new ArgumentNullException(nameof(data1D));
        }

        var length = (ulong)data1D.LongLength;
        if ((ncols != 0 && nrows > length / ncols) || nrows * ncols != length)
        {
            throw new ArgumentException("The feature buffer length must equal nrows times ncols.", nameof(data1D));
        }

        ValidateLabelCount(labels, nrows, nameof(labels));
        var output = NativeMethods.XGDMatrixCreateFromMat(
            data1D, nrows, ncols, missing, out var handle);

        ThrowIfError(output);
        m_safeDMatrixHandle = new SafeDMatrixHandle(handle);

        if (labels != null)
        {
            var initialized = false;
            try
            {
                SetFloatInfo(Fields.label, labels);
                initialized = true;
            }
            finally
            {
                if (!initialized)
                {
                    m_safeDMatrixHandle.Dispose();
                }
            }
        }
    }

    /// <summary>
    /// Creates a DMatrix from a 1D array of float values with specified dimensions and multi-output
    /// labels, where each row of <paramref name="labels"/> contains the target values for one sample.
    /// Label rows must be rectangular, with one label row per sample.
    /// </summary>
    /// <param name="data1D">The features in row-major order, with exactly <c>nrows * ncols</c> elements.</param>
    /// <param name="nrows">Number of rows in the matrix.</param>
    /// <param name="ncols">Number of columns in the matrix.</param>
    /// <param name="labels">2D array of labels shaped <c>[n_samples, n_outputs]</c>.</param>
    /// <param name="missing">Value to be treated as missing in the dataset. Default is float.NaN.</param>
    /// <exception cref="DllFailException">Thrown when the native XGBoost library encounters an error during matrix creation.</exception>
    public DMatrix(float[] data1D, ulong nrows, ulong ncols, float[][] labels, float missing = DefaultMissing)
        : this(data1D, nrows, ncols, FlattenLabels(labels, nrows), missing)
    {
    }

    /// <summary>
    /// Creates a DMatrix from a CSV file. The file path is passed to XGBoost as
    /// <c>filePath?format=csv</c> per the XGBoost URI convention.
    /// </summary>
    /// <param name="filePath">Path to the CSV file.</param>
    /// <param name="labelColumn">
    /// Zero-based index of the column to use as the label. When <c>null</c> (default),
    /// no label column is inferred from the file; labels can be assigned afterwards via
    /// <see cref="Label"/>.
    /// </param>
    /// <param name="silent">If <c>true</c>, suppresses XGBoost loading messages.</param>
    /// <exception cref="DllFailException">Thrown when the native XGBoost library encounters an error during matrix creation.</exception>
    public static DMatrix FromCsvFile(string filePath, int? labelColumn = null, bool silent = true)
    {
        var uri = labelColumn.HasValue
            ? filePath + "?format=csv&label_column=" + labelColumn.Value
            : filePath + "?format=csv";
        return FromFile(uri, silent);
    }

    /// <summary>
    /// Creates a DMatrix from a LIBSVM file. The file path is passed to XGBoost as
    /// <c>filePath?format=libsvm</c> per the XGBoost URI convention.
    /// </summary>
    /// <param name="filePath">Path to the LIBSVM file.</param>
    /// <param name="silent">If <c>true</c>, suppresses XGBoost loading messages.</param>
    /// <exception cref="DllFailException">Thrown when the native XGBoost library encounters an error during matrix creation.</exception>
    public static DMatrix FromLibSvmFile(string filePath, bool silent = true) =>
        FromFile(filePath + "?format=libsvm", silent);

    public void SetFeatureNames(string[] featureNames) => SetFeatureInfo(featureNames, Fields.feature_name);

    public string[] GetFeatureNames() => GetFeatureInfo(Fields.feature_name);

    public void SetFeatureTypes(string[] featureTypes) => SetFeatureInfo(featureTypes, Fields.feature_type);

    public string[] GetFeatureTypes() => GetFeatureInfo(Fields.feature_type);

    static DMatrix FromFile(string uri, bool silent)
    {
        var config = System.Text.Json.JsonSerializer.Serialize(
            new
            {
                uri,
                silent = silent ? 1 : 0,
            },
            new System.Text.Json.JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            });

        var configBytes = System.Text.Encoding.UTF8.GetBytes(config + '\0');
        var output = NativeMethods.XGDMatrixCreateFromURI(configBytes, out var handle);

        ThrowIfError(output);
        return new DMatrix(new SafeDMatrixHandle(handle));
    }

    internal ulong GetRowCount()
    {
        ThrowIfError(NativeMethods.XGDMatrixNumRow(Handle, out var rowCount));
        return rowCount;
    }

    internal DMatrix Slice(int[] indices)
    {
        ThrowIfError(NativeMethods.XGDMatrixSliceDMatrix(
            Handle, indices, (ulong)indices.Length, out var handle));
        return new DMatrix(new SafeDMatrixHandle(handle));
    }

    DMatrix(SafeDMatrixHandle handle)
    {
        m_safeDMatrixHandle = handle;
    }

    static float[] FlattenLabels(float[][] labels, ulong rows)
    {
        if (labels == null)
        {
            return null;
        }
        if ((ulong)labels.LongLength != rows)
        {
            throw new ArgumentException("There must be one label row per sample.", nameof(labels));
        }

        return labels.Length == 0 ? [] : Flatten2DArray(labels, nameof(labels)).Values;
    }

    static void ValidateLabelCount(float[] labels, ulong rows, string parameterName)
    {
        if (labels != null && labels.Length != 0 && (rows == 0 || (ulong)labels.LongLength % rows != 0))
        {
            throw new ArgumentException("The label count must be a multiple of the sample count.", parameterName);
        }
    }

    static (float[] Values, ulong Rows, ulong Columns) Flatten2DArray(float[][] data, string parameterName)
    {
        if (data == null)
        {
            throw new ArgumentNullException(parameterName);
        }
        if (data.Length == 0 || data[0] == null)
        {
            throw new ArgumentException("Provide at least one row and no null rows.", parameterName);
        }

        var width = data[0].Length;
        var result = new float[checked(data.Length * width)];
        for (var i = 0; i < data.Length; i++)
        {
            var row = data[i];
            if (row == null || row.Length != width)
            {
                throw new ArgumentException("All rows must be non-null and have the same length.", parameterName);
            }
            Array.Copy(row, 0, result, i * width, width);
        }
        return (result, (ulong)data.LongLength, (ulong)width);
    }

    float[] GetFloatInfo(string field)
    {
        var output = NativeMethods.XGDMatrixGetFloatInfo(
            Handle, field, out var lengthULong, out var result);
        ThrowIfError(output);

        var length = (int)lengthULong;
        var floatInfo = new float[length];
        Marshal.Copy(result, floatInfo, 0, length);

        return floatInfo;
    }

    void SetFloatInfo(string field, float[] floatInfo)
    {
        var length = (ulong)floatInfo.Length;
        var output = NativeMethods.XGDMatrixSetFloatInfo(Handle, field, floatInfo, length);
        ThrowIfError(output);
    }

    void SetFeatureInfo(string[] featureInfo, string field)
    {
        var length = (ulong)featureInfo.Length;
        var output = NativeMethods.XGDMatrixSetStrFeatureInfo(Handle, field, featureInfo, length);
        ThrowIfError(output);
    }

    string[] GetFeatureInfo(string field)
    {
        var output = NativeMethods.XGDMatrixGetStrFeatureInfo(Handle, field, out var lengthULong, out var result);
        ThrowIfError(output);

        var length = (int)lengthULong;
        var featureInfo = new string[length];
        for (var i = 0; i < length; i++)
        {
            IntPtr strPtr = Marshal.ReadIntPtr(result, i * IntPtr.Size);
            featureInfo[i] = Marshal.PtrToStringAnsi(strPtr);
        }

        return featureInfo;
    }

    static void ThrowIfError(int output)
    {
        if (output != 0)
        {
            throw new DllFailException(NativeMethods.XGBGetLastError());
        }
    }

    void DisposeManagedResources()
    {
        m_safeDMatrixHandle?.Dispose();
    }

    #region Dispose
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    // Dispose(bool disposing) executes in two distinct scenarios.
    // If disposing equals true, the method has been called directly
    // or indirectly by a user's code. Managed and unmanaged resources
    // can be disposed.
    // If disposing equals false, the method has been called by the 
    // runtime from inside the finalizer and you should not reference 
    // other objects. Only unmanaged resources can be disposed.
    protected virtual void Dispose(bool disposing)
    {
        // Dispose only if we have not already disposed.
        if (!m_disposed)
        {
            // If disposing equals true, dispose all managed and unmanaged resources.
            // I.e. dispose managed resources only if true, unmanaged always.
            if (disposing)
            {
                DisposeManagedResources();
            }

            // Call the appropriate methods to clean up unmanaged resources here.
            // If disposing is false, only the following code is executed.
        }
        m_disposed = true;
    }

    volatile bool m_disposed = false;
    #endregion
}
