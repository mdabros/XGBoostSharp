using System.Collections.Generic;

namespace XGBoostSharp;

/// <summary>
/// Holds the aggregated evaluation metrics for a single boosting iteration
/// produced by <see cref="XGBModelBase.CrossValidate"/>.
/// </summary>
public sealed class CvIterationResult
{
    /// <summary>Gets the zero-based boosting iteration index.</summary>
    public int Iteration { get; }

    /// <summary>
    /// Mean of each metric computed on the training folds, keyed by metric
    /// name (e.g. <c>"train-rmse"</c>).
    /// </summary>
    public IReadOnlyDictionary<string, double> TrainMean { get; }

    /// <summary>Standard deviation of each training metric across folds.</summary>
    public IReadOnlyDictionary<string, double> TrainStd { get; }

    /// <summary>
    /// Mean of each metric computed on the validation folds, keyed by metric
    /// name (e.g. <c>"test-rmse"</c>).
    /// </summary>
    public IReadOnlyDictionary<string, double> TestMean { get; }

    /// <summary>Standard deviation of each validation metric across folds.</summary>
    public IReadOnlyDictionary<string, double> TestStd { get; }

    internal CvIterationResult(
        int iteration,
        IReadOnlyDictionary<string, double> trainMean,
        IReadOnlyDictionary<string, double> trainStd,
        IReadOnlyDictionary<string, double> testMean,
        IReadOnlyDictionary<string, double> testStd)
    {
        Iteration = iteration;
        TrainMean = trainMean;
        TrainStd = trainStd;
        TestMean = testMean;
        TestStd = testStd;
    }
}
