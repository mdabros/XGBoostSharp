using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using static XGBoostSharp.Lib.NativeApi;
using static XGBoostSharp.Lib.ParameterNames;

namespace XGBoostSharp.Lib;

public class Booster : IDisposable
{
    readonly SafeBoosterHandle m_safeBoosterHandle;

    public Booster(IDictionary<string, object> parameters, DMatrix train)
        : this(train)
    {
        var initialized = false;
        try
        {
            SetParameters(parameters);
            initialized = true;
        }
        finally
        {
            if (!initialized)
            {
                m_safeBoosterHandle.Dispose();
            }
        }
    }

    public Booster(DMatrix train)
    {
        var trainHandle = train.SafeHandle;
        var trainRef = false;
        try
        {
            // P/Invoke cannot marshal arrays of SafeHandle.
            trainHandle.DangerousAddRef(ref trainRef);
            ThrowIfError(NativeMethods.XGBoosterCreate([trainHandle.DangerousGetHandle()], 1, out var handle));
            m_safeBoosterHandle = handle;
        }
        finally
        {
            if (trainRef) trainHandle.DangerousRelease();
        }
    }

    public Booster(string fileName)
    {
        ThrowIfError(NativeMethods.XGBoosterCreate(null, 0, out var handle));
        m_safeBoosterHandle = handle;
        var loaded = false;
        try
        {
            ThrowIfError(NativeMethods.XGBoosterLoadModel(m_safeBoosterHandle, Utf8(fileName)));
            loaded = true;
        }
        finally
        {
            if (!loaded)
            {
                m_safeBoosterHandle.Dispose();
            }
        }
    }

    public Booster(byte[] bytes)
    {
        if (bytes == null) throw new ArgumentNullException(nameof(bytes));
        if (bytes.Length == 0) throw new ArgumentException("Model data cannot be empty.", nameof(bytes));
        ThrowIfError(NativeMethods.XGBoosterCreate(null, 0, out var boosterHandle));
        m_safeBoosterHandle = boosterHandle;
        var loaded = false;
        try
        {
            ThrowIfError(NativeMethods.XGBoosterLoadModelFromBuffer(m_safeBoosterHandle, bytes, (ulong)bytes.Length));
            loaded = true;
        }
        finally
        {
            if (!loaded)
            {
                m_safeBoosterHandle.Dispose();
            }
        }
    }

    public byte[] SaveRaw(string rawFormat = ModelFormat.Ubj)
    {
        var jsonConfig = SerializeConfig(new { format = rawFormat });
        ThrowIfError(NativeMethods.XGBoosterSaveModelToBuffer(m_safeBoosterHandle,
            jsonConfig, out var outLen, out var outDptr));

        var buffer = new byte[checked((int)outLen)];
        Marshal.Copy(outDptr, buffer, 0, buffer.Length);
        GC.KeepAlive(m_safeBoosterHandle);
        return buffer;
    }

    public void Update(DMatrix train, int iteration) =>
        ThrowIfError(NativeMethods.XGBoosterUpdateOneIter(m_safeBoosterHandle, iteration, train.SafeHandle));

    internal string Evaluate(DMatrix train, DMatrix test, int iteration)
    {
        var trainHandle = train.SafeHandle;
        var testHandle = test.SafeHandle;
        var trainRef = false;
        var testRef = false;
        try
        {
            trainHandle.DangerousAddRef(ref trainRef);
            testHandle.DangerousAddRef(ref testRef);
            var result = IntPtr.Zero;
            WithUtf8Strings(["train", "test"], names => NativeMethods.XGBoosterEvalOneIter(
                m_safeBoosterHandle, iteration,
                [trainHandle.DangerousGetHandle(), testHandle.DangerousGetHandle()], names, 2, out result));
            var evaluation = ReadUtf8(result);
            GC.KeepAlive(m_safeBoosterHandle);
            return evaluation;
        }
        finally
        {
            if (testRef) testHandle.DangerousRelease();
            if (trainRef) trainHandle.DangerousRelease();
        }
    }

    public float[] Predict(DMatrix test)
    {
        if (test == null)
        {
            throw new ArgumentNullException(nameof(test));
        }

        var configBytes = Utf8(
            """{"type":0,"training":false,"iteration_begin":0,"iteration_end":0,"strict_shape":false}""");
        ThrowIfError(NativeMethods.XGBoosterPredictFromDMatrix(
            m_safeBoosterHandle, test.SafeHandle, configBytes, out var shapePtr, out var dims, out var predsPtr));
        return CopyPredictions(predsPtr, shapePtr, dims, out _);
    }

    public Array Predict(
        DMatrix data,
        bool outputMargin = false,
        bool predLeaf = false,
        bool predContribs = false,
        bool approxContribs = false,
        bool predInteractions = false,
        bool training = false,
        (int, int) iterationRange = default,
        bool strictShape = false)
    {
        if (data == null)
        {
            throw new ArgumentNullException(nameof(data));
        }

        var args = new Dictionary<string, object>
        {
            { PredictionType.type, PredictionType.TypeNormal },
            { PredictionType.training, training },
            { PredictionType.iteration_begin, iterationRange.Item1 },
            { PredictionType.iteration_end, iterationRange.Item2 },
            { PredictionType.strict_shape, strictShape },
        };

        void AssignType(int t)
        {
            if ((int)args[PredictionType.type] != PredictionType.TypeNormal)
            {
                throw new InvalidOperationException("One type of prediction at a time.");
            }
            args[PredictionType.type] = t;
        }

        if (outputMargin) AssignType(PredictionType.TypeOutputMargin);
        if (predContribs)
        {
            AssignType(approxContribs
            ? PredictionType.TypePredContribsApprox
            : PredictionType.TypePredContribs);
        }

        if (predInteractions)
        {
            AssignType(approxContribs
            ? PredictionType.TypePredInteractionsApprox
            : PredictionType.TypePredInteractions);
        }

        if (predLeaf) AssignType(PredictionType.TypePredLeaf);

        var configBytes = SerializeConfig(args);

        ThrowIfError(NativeMethods.XGBoosterPredictFromDMatrix(
            m_safeBoosterHandle, data.SafeHandle, configBytes, out var shapePtr, out var dims, out var predsPtr));

        return ProcessPredictions(predsPtr, shapePtr, dims);
    }

    float[] CopyPredictions(IntPtr predsPtr, IntPtr shapePtr, ulong dims, out long[] shape)
    {
        shape = ReadShape(shapePtr, dims);
        var length = 1;
        foreach (var dimension in shape)
        {
            length = checked(length * (int)dimension);
        }

        var predictions = ReadFloats(predsPtr, (ulong)length);
        GC.KeepAlive(m_safeBoosterHandle);
        return predictions;
    }

    Array ProcessPredictions(IntPtr predsPtr, IntPtr shapePtr, ulong dims)
    {
        var predictions = CopyPredictions(predsPtr, shapePtr, dims, out var shape);
        /*
         * The prediction response can be anything from a 1D float array to a 4D array.
         * It all depends on the options you pass.
         * https://xgboost.readthedocs.io/en/stable/prediction.html#prediction-options
         * This means that the return type is determined at runtime. We can't use generics.
         */
        return dims switch
        {
            1 => predictions,
            2 => Reshape(predictions, (int)shape[0], (int)shape[1]),
            3 => Reshape(predictions, (int)shape[0], (int)shape[1], (int)shape[2]),
            4 => Reshape(predictions, (int)shape[0], (int)shape[1], (int)shape[2], (int)shape[3]),
            _ => throw new InvalidOperationException("Unsupported number of dimensions."),
        };
    }

    static float[,] Reshape(float[] array, int dim1, int dim2)
    {
        var result = new float[dim1, dim2];
        Buffer.BlockCopy(array, 0, result, 0, array.Length * sizeof(float));
        return result;
    }

    static float[,,] Reshape(float[] array, int dim1, int dim2, int dim3)
    {
        var result = new float[dim1, dim2, dim3];
        Buffer.BlockCopy(array, 0, result, 0, array.Length * sizeof(float));
        return result;
    }

    static float[,,,] Reshape(float[] array, int dim1, int dim2, int dim3, int dim4)
    {
        var result = new float[dim1, dim2, dim3, dim4];
        Buffer.BlockCopy(array, 0, result, 0, array.Length * sizeof(float));
        return result;
    }

    public void SetParameters(IDictionary<string, object> parameters)
    {
        var nfi = new NumberFormatInfo { NumberDecimalSeparator = "." };

        // XGBoost 3.5 validates num_class when the multiclass objective is set.
        if (parameters.TryGetValue(num_class, out var numClass))
        {
            SetParameter(num_class, ((int)numClass).ToString());
        }

        foreach (var kvp in parameters)
        {
            if (kvp.Key == num_class)
            {
                continue;
            }

            var valueAsString = kvp.Value switch
            {
                int intValue => intValue.ToString(),
                float floatValue => floatValue.ToString(nfi),
                bool boolValue => boolValue.ToString(),
                string stringValue => stringValue,
                _ => throw new ArgumentException($"Unsupported parameter type: {kvp.Value.GetType()}"),
            };

            SetParameter(kvp.Key, valueAsString);
        }
    }

    public static void PrintParameters(IDictionary<string, object> parameters)
    {
        foreach (var kvp in parameters)
        {
            var valueAsString = kvp.Value switch
            {
                int intValue => intValue.ToString(),
                float floatValue => floatValue.ToString(CultureInfo.InvariantCulture),
                bool boolValue => boolValue.ToString(),
                string stringValue => stringValue,
                _ => throw new ArgumentException($"Unsupported parameter type: {kvp.Value.GetType()}"),
            };

            Console.WriteLine($"{kvp.Key}: {valueAsString}");
        }
    }

    public void SetParameter(string name, string val) =>
        ThrowIfError(NativeMethods.XGBoosterSetParam(m_safeBoosterHandle, Utf8(name), Utf8(val)));

    public void Save(string fileName) =>
        ThrowIfError(NativeMethods.XGBoosterSaveModel(m_safeBoosterHandle, Utf8(fileName)));

    public string[] DumpModelEx(string fmap, int with_stats)
    {
        ThrowIfError(NativeMethods.XGBoosterDumpModel(
            m_safeBoosterHandle, Utf8(fmap), with_stats, out var length, out var treePtr));
        var trees = ReadStrings(treePtr, length);
        GC.KeepAlive(m_safeBoosterHandle);
        for (var i = 0; i < trees.Length; i++)
        {
            trees[i] = $"booster[{i}]\n{trees[i]}";
        }
        return trees;
    }

    public Dictionary<string, float> FeatureScore(string importanceType)
    {
        var jsonImportanceType = SerializeConfig(new { importance_type = importanceType });

        // See: https://xgboost.readthedocs.io/en/stable/dev/group__Booster.html#ga13c99414c4631fff42b81be28ecd52bd
        var result = NativeMethods.XGBoosterFeatureScore(
            m_safeBoosterHandle,
            jsonImportanceType,
            out var nOutFeatures,
            out var featuresHandle,
            out var outDim,
            out var shapeHandle,
            out var scoresHandle);

        ThrowIfError(result);

        var shape = ReadShape(shapeHandle, outDim);
        if (shape.Length == 0 || shape[0] != checked((long)nOutFeatures) ||
            shape.Length > 2 || (shape.Length == 2 && shape[1] != 1))
        {
            throw new NotSupportedException("Feature importance requires one score per feature.");
        }

        var featureNames = ReadStrings(featuresHandle, nOutFeatures);
        var scoreArray = ReadFloats(scoresHandle, nOutFeatures);
        GC.KeepAlive(m_safeBoosterHandle);

        var results = new Dictionary<string, float>();
        for (var i = 0; i < featureNames.Length; i++)
        {
            results[featureNames[i]] = scoreArray[i];
        }

        return results;
    }

    void DisposeManagedResources()
    {
        m_safeBoosterHandle?.Dispose();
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
