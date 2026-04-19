using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using XGBoostSharp.Lib;

namespace XGBoostSharp;

public abstract class XGBModelBase : IDisposable
{
    protected IDictionary<string, object> m_parameters = new Dictionary<string, object>();
    protected Booster m_booster;

    protected Booster Train(IDictionary<string, object> parameters, DMatrix dTrain)
    {
        var iterations = (int)m_parameters[ParameterNames.n_estimators];
        var booster = new Booster(parameters, dTrain);
        for (var i = 0; i < iterations; i++)
        {
            booster.Update(dTrain, i);
        }
        return booster;
    }

    // Note that file name extension decides which format the model is saved as.
    // Options are *.json and *.ubj. *.json is recommended.
    // See https://xgboost.readthedocs.io/en/stable/tutorials/saving_model.html
    public void SaveModelToFile(string fileName) =>
        m_booster.Save(fileName);

    public byte[] SaveModelToByteArray(string format) =>
        m_booster.SaveRaw(format);

    public string[] DumpModelEx(string fmap = "", int with_stats = 0) =>
        m_booster.DumpModelEx(fmap, with_stats);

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
        return m_booster.Predict(
            data,
            outputMargin,
            predLeaf,
            predContribs,
            approxContribs,
            predInteractions,
            training,
            iterationRange,
            strictShape);
    }

    public Dictionary<string, float> GetFeatureImportance(
        string importanceType = Parameters.ImportanceType.Weight) =>
            m_booster.FeatureScore(importanceType);

    /// <summary>
    /// Converts a multi-output prediction <see cref="Array"/> (returned by
    /// <see cref="Predict(DMatrix,bool,bool,bool,bool,bool,bool,ValueTuple{int,int},bool)"/> with
    /// <c>strictShape: true</c>) into a jagged <c>float[][]</c> shaped
    /// <c>[n_samples, n_outputs]</c>.
    /// </summary>
    protected static float[][] ExtractMultiOutputPredictions(Array predictions)
    {
        var array2D = (float[,])predictions;
        var sampleCount = array2D.GetLength(0);
        var outputCount = array2D.GetLength(1);
        var rowByteCount = outputCount * sizeof(float);
        var result = new float[sampleCount][];
        for (var i = 0; i < sampleCount; i++)
        {
            result[i] = new float[outputCount];
            Buffer.BlockCopy(array2D, i * rowByteCount, result[i], 0, rowByteCount);
        }
        return result;
    }

    /// <summary>
    /// Performs k-fold cross-validation using the current model parameters.
    /// </summary>
    /// <param name="dTrain">The full training <see cref="DMatrix"/>.</param>
    /// <param name="nFold">Number of folds. Must be ≥ 2.</param>
    /// <param name="metrics">
    /// Evaluation metric(s) to record (e.g. <c>"rmse"</c>, <c>"auc"</c>).
    /// When empty the metric implied by the objective is used.
    /// </param>
    /// <param name="seed">Random seed used to shuffle the row indices before splitting.</param>
    /// <returns>
    /// An array of <see cref="CvIterationResult"/> – one entry per boosting round –
    /// containing the mean and standard deviation of every requested metric across
    /// all folds for both the training and the validation partitions.
    /// </returns>
    public CvIterationResult[] CrossValidate(
        DMatrix dTrain,
        int nFold = 3,
        IEnumerable<string> metrics = null,
        int seed = 0)
    {
        if (dTrain == null) throw new ArgumentNullException(nameof(dTrain));
        if (nFold < 2) throw new ArgumentOutOfRangeException(nameof(nFold), "nFold must be >= 2.");

        var nRounds = (int)m_parameters[ParameterNames.n_estimators];

        // Build parameters, injecting any extra evaluation metrics.
        var parameters = new Dictionary<string, object>(m_parameters);
        parameters.Remove(ParameterNames.n_estimators);

        var metricList = metrics?.ToList() ?? new List<string>();

        // Determine row indices and split them into folds.
        ThrowIfError(NativeMethods.XGDMatrixGetFloatInfo(
            dTrain.Handle, Fields.label, out var nRows, out _));

        var allIndices = Enumerable.Range(0, (int)nRows).ToArray();
        Shuffle(allIndices, seed);
        var folds = SplitIntoFolds(allIndices, nFold);

        // Allocate per-fold boosters; keep references for native eval calls.
        var foldBoosters = new Booster[nFold];
        var trainDMats = new DMatrix[nFold];
        var testDMats = new DMatrix[nFold];

        try
        {
            for (var f = 0; f < nFold; f++)
            {
                var testIdx = folds[f];
                var trainIdx = Enumerable.Range(0, nFold)
                    .Where(i => i != f)
                    .SelectMany(i => folds[i])
                    .ToArray();

                trainDMats[f] = SliceDMatrix(dTrain, trainIdx);
                testDMats[f] = SliceDMatrix(dTrain, testIdx);

                var foldParams = new Dictionary<string, object>(parameters);
                foreach (var metric in metricList)
                {
                    // XGBoost accepts repeated 'eval_metric' set calls.
                    foldParams[ParameterNames.eval_metric] = metric;
                }

                foldBoosters[f] = new Booster(foldParams, trainDMats[f]);
            }

            var results = new CvIterationResult[nRounds];

            for (var i = 0; i < nRounds; i++)
            {
                // Collect metric values per fold.
                var trainValues = new Dictionary<string, List<double>>();
                var testValues = new Dictionary<string, List<double>>();

                for (var f = 0; f < nFold; f++)
                {
                    foldBoosters[f].Update(trainDMats[f], i);

                    // Evaluate on both train and test partitions.
                    var dmats = new[] { trainDMats[f].Handle, testDMats[f].Handle };
                    var evnames = new[] { "train", "test" };

                    ThrowIfError(NativeMethods.XGBoosterEvalOneIter(
                        foldBoosters[f].Handle, i, dmats, evnames, (ulong)dmats.Length,
                        out var evalStrPtr));

                    var evalStr = Marshal.PtrToStringAnsi(evalStrPtr);
                    ParseEvalString(evalStr, trainValues, testValues);
                }

                results[i] = AggregateMetrics(i, trainValues, testValues);
            }

            return results;
        }
        finally
        {
            for (var f = 0; f < nFold; f++)
            {
                foldBoosters[f]?.Dispose();
                trainDMats[f]?.Dispose();
                testDMats[f]?.Dispose();
            }
        }
    }

    static DMatrix SliceDMatrix(DMatrix src, int[] indices)
    {
        ThrowIfError(NativeMethods.XGDMatrixSliceDMatrix(
            src.Handle, indices, (ulong)indices.Length, out var handle));
        return DMatrix.FromHandle(handle);
    }

    static int[][] SplitIntoFolds(int[] indices, int nFold)
    {
        var n = indices.Length;
        var folds = new int[nFold][];
        for (var f = 0; f < nFold; f++)
        {
            var start = (long)f * n / nFold;
            var end = (long)(f + 1) * n / nFold;
            folds[f] = indices.Skip((int)start).Take((int)(end - start)).ToArray();
        }
        return folds;
    }

    static void Shuffle(int[] array, int seed)
    {
        var rng = new Random(seed);
        for (var i = array.Length - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (array[i], array[j]) = (array[j], array[i]);
        }
    }

    /// <summary>
    /// Parses an XGBoost eval string of the form
    /// <c>[iter]\ttrain-rmse:0.5\ttest-rmse:0.4</c>
    /// and accumulates each metric value into <paramref name="trainValues"/>
    /// or <paramref name="testValues"/> according to the dataset name prefix.
    /// </summary>
    static void ParseEvalString(
        string evalStr,
        Dictionary<string, List<double>> trainValues,
        Dictionary<string, List<double>> testValues)
    {
        if (string.IsNullOrWhiteSpace(evalStr)) return;

        // Format: "[0]\ttrain-rmse:0.350524\ttest-rmse:0.406337"
        var parts = evalStr.Split('\t');
        foreach (var part in parts.Skip(1))   // Skip the "[iter]" token.
        {
            var colonIdx = part.LastIndexOf(':');
            if (colonIdx < 0) continue;

            var key = part.Substring(0, colonIdx).Trim();
            var valueStr = part.Substring(colonIdx + 1).Trim();

            if (!double.TryParse(valueStr, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var value))
            {
                continue;
            }

            if (key.StartsWith("train-", StringComparison.Ordinal))
            {
                AccumulateValue(trainValues, key, value);
            }
            else if (key.StartsWith("test-", StringComparison.Ordinal))
            {
                AccumulateValue(testValues, key, value);
            }
        }
    }

    static void AccumulateValue(Dictionary<string, List<double>> dict, string key, double value)
    {
        if (!dict.TryGetValue(key, out var list))
        {
            list = new List<double>();
            dict[key] = list;
        }
        list.Add(value);
    }

    static CvIterationResult AggregateMetrics(
        int iteration,
        Dictionary<string, List<double>> trainValues,
        Dictionary<string, List<double>> testValues)
    {
        static (IReadOnlyDictionary<string, double> mean, IReadOnlyDictionary<string, double> std)
            Aggregate(Dictionary<string, List<double>> src)
        {
            var mean = new Dictionary<string, double>();
            var std = new Dictionary<string, double>();
            foreach (var kvp in src)
            {
                var avg = kvp.Value.Average();
                mean[kvp.Key] = avg;
                var variance = kvp.Value.Average(v => (v - avg) * (v - avg));
                std[kvp.Key] = Math.Sqrt(variance);
            }
            return (mean, std);
        }

        var (trainMean, trainStd) = Aggregate(trainValues);
        var (testMean, testStd) = Aggregate(testValues);
        return new CvIterationResult(iteration, trainMean, trainStd, testMean, testStd);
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
        m_booster?.Dispose();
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
