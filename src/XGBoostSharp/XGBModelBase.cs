using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
        var trained = false;
        try
        {
            for (var i = 0; i < iterations; i++)
            {
                booster.Update(dTrain, i);
            }
            trained = true;
            return booster;
        }
        finally
        {
            if (!trained)
            {
                booster.Dispose();
            }
        }
    }

    protected void FitCore(DMatrix matrix)
    {
        var previous = m_booster;
        m_booster = Train(m_parameters, matrix);
        previous?.Dispose();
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
    /// <remarks>
    /// Rows are shuffled and split without stratification or grouping. Each fold trains
    /// a separate model; this method does not fit or replace the current model.
    /// If a metric is undefined on any fold, its mean and standard deviation are NaN.
    /// </remarks>
    /// <param name="dTrain">The full training <see cref="DMatrix"/>.</param>
    /// <param name="nFold">Number of folds. Must be between 2 and the number of rows, inclusive.</param>
    /// <param name="metrics">
    /// Evaluation metric(s) to record (e.g. <c>"rmse"</c>, <c>"auc"</c>).
    /// When omitted or empty, the configured metric or the objective's default metric is used.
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
        if (dTrain == null)
        {
            throw new ArgumentNullException(nameof(dTrain));
        }

        var rowCount = dTrain.GetRowCount();
        if (nFold < 2 || (ulong)nFold > rowCount)
        {
            throw new ArgumentOutOfRangeException(nameof(nFold), "The fold count must be between 2 and the number of rows.");
        }

        var nRounds = (int)m_parameters[ParameterNames.n_estimators];
        var parameters = new Dictionary<string, object>(m_parameters);
        parameters.Remove(ParameterNames.n_estimators);

        var metricNames = metrics?.ToArray() ?? [];
        var allIndices = Enumerable.Range(0, checked((int)rowCount)).ToArray();
        Shuffle(allIndices, seed);
        var folds = SplitIntoFolds(allIndices, nFold);
        var foldModels = new (Booster Booster, DMatrix Train, DMatrix Test)[nFold];

        try
        {
            for (var f = 0; f < nFold; f++)
            {
                var testIdx = folds[f];
                var trainIdx = Enumerable.Range(0, nFold)
                    .Where(i => i != f)
                    .SelectMany(i => folds[i])
                    .ToArray();

                ref var fold = ref foldModels[f];
                fold.Train = dTrain.Slice(trainIdx);
                fold.Test = dTrain.Slice(testIdx);
                fold.Booster = new Booster(parameters, fold.Train);

                foreach (var metric in metricNames)
                {
                    fold.Booster.SetParameter(ParameterNames.eval_metric, metric);
                }
            }

            var results = new CvIterationResult[nRounds];

            for (var i = 0; i < nRounds; i++)
            {
                var trainValues = new Dictionary<string, List<double>>();
                var testValues = new Dictionary<string, List<double>>();

                foreach (var fold in foldModels)
                {
                    fold.Booster.Update(fold.Train, i);
                    var evalStr = fold.Booster.Evaluate(fold.Train, fold.Test, i);
                    ParseEvalString(evalStr, trainValues, testValues);
                }

                results[i] = AggregateMetrics(i, trainValues, testValues);
            }

            return results;
        }
        finally
        {
            foreach (var fold in foldModels)
            {
                fold.Booster?.Dispose();
                fold.Train?.Dispose();
                fold.Test?.Dispose();
            }
        }
    }

    static int[][] SplitIntoFolds(int[] indices, int nFold)
    {
        var n = indices.Length;
        var folds = new int[nFold][];
        for (var f = 0; f < nFold; f++)
        {
            var start = (long)f * n / nFold;
            var end = (long)(f + 1) * n / nFold;
            folds[f] = [.. indices.Skip((int)start).Take((int)(end - start))];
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
            if (colonIdx < 0)
            {
                throw new FormatException($"Invalid XGBoost evaluation entry: '{part}'.");
            }

            var key = part.Substring(0, colonIdx).Trim();
            var value = ParseMetricValue(part.Substring(colonIdx + 1).Trim());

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

    static double ParseMetricValue(string value) => value.ToLowerInvariant() switch
    {
        // XGBoost formats these with the platform's C++ runtime.
        "nan" or "-nan" or "nan(ind)" or "-nan(ind)" => double.NaN,
        "inf" or "+inf" => double.PositiveInfinity,
        "-inf" => double.NegativeInfinity,
        _ => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture),
    };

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
