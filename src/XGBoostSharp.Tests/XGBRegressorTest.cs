using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using XGBoostSharp.Lib;
using static XGBoostSharp.Parameters;

namespace XGBoostSharp.Test;

[TestClass]
public class XGBRegressorTest
{
    const string TEST_FILE = "tmpfile.json";

    [TestInitialize, TestCleanup]
    public void Reset()
    {
        if (File.Exists(TEST_FILE))
        {
            File.Delete(TEST_FILE);
        }
    }

    [TestMethod]
    public void XGBRegressorTest_Predict()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        var actual = sut.Predict(dataTest);
        var expected = TestUtils.ExpectedRegressionPredictions;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_LoadMissingModel_ReportsNativeError()
    {
        var missingModel = Path.Combine(Path.GetTempPath(), $"xgboost-{Guid.NewGuid():N}.json");

        var exception = Assert.ThrowsExactly<XGBoostException>(() => XGBRegressor.LoadFromFile(missingModel));

        Assert.Contains(Path.GetFileName(missingModel), exception.Message);
    }

    [TestMethod]
    public void XGBRegressorTest_FitAfterDisposal_ThrowsObjectDisposedException()
    {
        var sut = CreateSut();
        sut.Dispose();

        Assert.ThrowsExactly<ObjectDisposedException>(() => sut.Fit(TestUtils.DataTrain, TestUtils.LabelsTrain));
    }

    [TestMethod]
    public void XGBRegressorTest_FailedRefit_PreservesPreviousModel()
    {
        using var sut = CreateSut();
        sut.Fit(TestUtils.DataTrain, TestUtils.LabelsTrain);
        var expected = sut.Predict(TestUtils.DataTest);

        sut.SetParameter("objective", "unknown-objective");

        var exception = Assert.ThrowsExactly<XGBoostException>(() => sut.Fit(TestUtils.DataTrain, TestUtils.LabelsTrain));

        Assert.Contains("unknown-objective", exception.Message);
        TestUtils.AssertAreEqual(expected, sut.Predict(TestUtils.DataTest));
    }

    [TestMethod]
    public void XGBRegressorTest_SaveAndLoad()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);
        var expected = sut.Predict(dataTest);
        sut.SaveModelToFile(TEST_FILE);

        var sutLoaded = XGBRegressor.LoadFromFile(TEST_FILE);
        var actual = sutLoaded.Predict(dataTest);

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow(ModelFormat.Json)]
    [DataRow(ModelFormat.Ubj)]
    public void XGBRegressorTest_SaveAndLoadRaw(string format)
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        var expected = sut.Predict(dataTest);
        var savedData = sut.SaveModelToByteArray(format);

        var sutLoaded = XGBRegressor.LoadFromByteArray(savedData);
        var actual = sutLoaded.Predict(dataTest);

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_SaveAndLoadWithParameters()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);
        var actual = sut.Predict(dataTest);
        sut.SaveModelToFile(TEST_FILE);

        using var sutLoaded = XGBRegressor.LoadFromFile(TEST_FILE);
        var expected = sutLoaded.Predict(dataTest);

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_UsingDMatrixDirectly()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        using var dMatrixTrain = new DMatrix(dataTrain, labelsTrain);
        sut.Fit(dMatrixTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var actual = sut.Predict(dMatrixTest);
        var expected = TestUtils.ExpectedRegressionPredictions;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_PredictionContributions()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        using var dMatrixTrain = new DMatrix(dataTrain, labelsTrain);
        sut.Fit(dMatrixTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var actualContributions = sut.Predict(dMatrixTest, predContribs: true);
        var expected = sut.Predict(dMatrixTest);

        // We want to check that the sum of the contributions(contributions +
        // last column, which is bias) is equal to the prediction.
        var actual = TestUtils.AggregateColumns(actualContributions,
            floats => floats.Sum());

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_PredictionContributionsApprox()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var actualContributions = sut.Predict(dMatrixTest, predContribs: true, approxContribs: true);
        var expected = sut.Predict(dMatrixTest);

        Assert.AreEqual(2, actualContributions.Rank);

        // We want to check that the sum of the contributions(contributions +
        // last column, which is bias) is equal to the prediction.
        var actual = TestUtils.AggregateColumns(actualContributions,
            floats => floats.Sum());

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_PredictionInteractions()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var actualInteractions = sut.Predict(dMatrixTest, predInteractions: true);
        var expected = sut.Predict(dMatrixTest);

        Assert.AreEqual(3, actualInteractions.Rank);

        var actual = TestUtils.AggregateColumns(actualInteractions,
            floats => floats.Sum());

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_PredictionLeaf()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var actualInteractions = sut.Predict(dMatrixTest, predLeaf: true);
        var actualLeafs = sut.Predict(dMatrixTest, predLeaf: true);

        Assert.AreEqual(2, actualLeafs.Rank);

        var expected = TestUtils.ExpectedRegressorPredictionLeafs;

        var actual = TestUtils.AggregateColumns(actualLeafs,
            floats => floats.Sum());

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_PredictWithStrictShape()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var predictionResult = sut.Predict(dMatrixTest, strictShape: true);

        Assert.AreEqual(2, predictionResult.Rank);

        var expected = TestUtils.ExpectedRegressionPredictions;

        var actual = TestUtils.FlattenArray(predictionResult);
        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_PredictWithOutputMargin()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var predictionResult = sut.Predict(dMatrixTest, outputMargin: true, strictShape: true);

        var expected = TestUtils.ExpectedRegressionPredictions;

        Assert.AreEqual(2, predictionResult.Rank);

        var actual = TestUtils.FlattenArray(predictionResult);
        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_PredictMultiOutput()
    {
        var dataTrain = TestUtils.DataTrainMultiOutput;
        var labelsTrain = TestUtils.LabelsTrainMultiOutputRegression;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTrain);
        var actual = sut.PredictMultiOutput(dMatrixTest);
        var expected = TestUtils.ExpectedMultiOutputRegressionPredictions;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_PredictMultiOutput_UsingDMatrixDirectly()
    {
        var dataTrain = TestUtils.DataTrainMultiOutput;
        var labelsTrain = TestUtils.LabelsTrainMultiOutputRegression;

        using var sut = CreateSut();
        using var dMatrixTrain = new DMatrix(dataTrain, labelsTrain);
        sut.Fit(dMatrixTrain);

        using var dMatrixTest = new DMatrix(dataTrain);
        var actual = sut.PredictMultiOutput(dMatrixTest);
        var expected = TestUtils.ExpectedMultiOutputRegressionPredictions;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_PredictMultiOutput_MultiOutputTreeStrategy()
    {
        var dataTrain = TestUtils.DataTrainMultiOutput;
        var labelsTrain = TestUtils.LabelsTrainMultiOutputRegression;

        using var sut = new XGBRegressor(nEstimators: 50, maxDepth: 3, learningRate: 0.3f,
            objective: Objective.Reg.SquaredError,
            treeMethod: TreeMethod.Hist,
            multiStrategy: MultiStrategy.MultiOutputTree);
        sut.Fit(dataTrain, labelsTrain);

        var actual = sut.PredictMultiOutput(dataTrain);

        TestUtils.AssertAreEqual(TestUtils.ExpectedMultiOutputRegressionPredictions_MultiOutputTree, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_DumpModelEx()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;

        using var sut = CreateSut(nEstimators: 3, maxDepth: 1);
        sut.Fit(dataTrain, labelsTrain);

        var actual = sut.DumpModelEx();
        var expected = TestUtils.ExpectedRegressorModelDump;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow(ImportanceType.Weight, new[] { 49f, 499f, 86f })]
    [DataRow(ImportanceType.Gain, new[] { 2.31486464f, 0.454449239f, 0.500057459f })]
    [DataRow(ImportanceType.Cover, new[] { 409.326538f, 439.118225f, 323.4535f })]
    [DataRow(ImportanceType.TotalGain, new[] { 113.428368f, 226.770172f, 43.00494f })]
    [DataRow(ImportanceType.TotalCover, new[] { 20057f, 219120f, 27817f })]
    public void XGBRegressorTest_GetFeatureImportance(string importanceType, float[] featureImportances)
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        var actual = sut.GetFeatureImportance(importanceType);

        var featureNames = new[] { "f0", "f1", "f2" };
        var expected = featureNames.Zip(featureImportances, (name, score) => new { name, score })
                                   .ToDictionary(x => x.name, x => x.score);

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBRegressorTest_CrossValidate_ReturnsAllMetricsForEachRound()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;

        using var dTrain = new DMatrix(dataTrain, labelsTrain);
        using var sut = CreateSut(nEstimators: 3);

        var results = sut.CrossValidate(dTrain, nFold: 3, metrics: ["rmse", "mae"]);

        Assert.AreEqual(3, results.Length);

        foreach (var r in results)
        {
            Assert.IsTrue(r.TrainMean["train-rmse"] > 0);
            Assert.IsTrue(r.TestMean["test-rmse"] > 0);
            Assert.IsTrue(r.TrainMean["train-mae"] > 0);
            Assert.IsTrue(r.TestMean["test-mae"] > 0);
            Assert.IsTrue(r.TrainStd["train-rmse"] >= 0);
            Assert.IsTrue(r.TestStd["test-rmse"] >= 0);
            Assert.IsTrue(r.TrainStd["train-mae"] >= 0);
            Assert.IsTrue(r.TestStd["test-mae"] >= 0);
        }
    }

    [TestMethod]
    public void XGBRegressorTest_CrossValidate_AggregatesFoldMetrics()
    {
        float[][] data = [[0], [1], [2]];
        using var dTrain = new DMatrix(data, [1.5f, 2.5f, 3.5f]);
        using var sut = new XGBRegressor(nEstimators: 1, learningRate: 0, nThread: 1, baseScore: 0.5f);

        var result = sut.CrossValidate(dTrain, nFold: 3).Single();

        // Each fold holds out one row, so the validation errors are 1, 2, and 3.
        Assert.AreEqual(0, result.Iteration);
        Assert.AreEqual(2.0, result.TestMean["test-rmse"], 1e-6);
        Assert.AreEqual(Math.Sqrt(2.0 / 3), result.TestStd["test-rmse"], 1e-6);
    }

    [TestMethod]
    public void XGBRegressorTest_CrossValidate_SupportsMultiOutputLabels()
    {
        var dataTrain = TestUtils.DataTrainMultiOutput;
        using var dTrain = new DMatrix(dataTrain, TestUtils.LabelsTrainMultiOutputRegression);
        using var sut = CreateSut(nEstimators: 1);

        var results = sut.CrossValidate(dTrain, nFold: dataTrain.Length);

        Assert.IsTrue(double.IsFinite(results[0].TestMean["test-rmse"]));
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(1)]
    public void XGBRegressorTest_CrossValidate_RejectsInvalidFoldCount(int offset)
    {
        float[][] dataTrain = [[0], [1]];
        float[][] labelsTrain = [[0, 1], [1, 2]];
        using var dTrain = new DMatrix(dataTrain, labelsTrain);
        using var sut = CreateSut(nEstimators: 1);

        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => sut.CrossValidate(dTrain, nFold: dataTrain.Length + offset));

        Assert.AreEqual("nFold", exception.ParamName);
    }

    // Specify all hyperparameters to make tests independant of changing
    // defaults.
    static XGBRegressor CreateSut(int nEstimators = 100,
        int maxDepth = 3, float learningRate = 0.1f)
    {
        return new XGBRegressor(
            nEstimators,
            maxDepth,
            maxLeaves: 0,
            maxBin: 256,
            growPolicy: GrowPolicy.DepthWise,
            learningRate,
            verbosity: 0,
            objective: Objective.Reg.SquaredError,
            booster: BoosterType.Gbtree,
            treeMethod: TreeMethod.Auto,
            nThread: -1,
            gamma: 0,
            minChildWeight: 1,
            maxDeltaStep: 0,
            subsample: 1,
            samplingMethod: SamplingMethod.Uniform,
            colSampleByTree: 1,
            colSampleByLevel: 1,
            colSampleByNode: 1,
            regAlpha: 0,
            regLambda: 1,
            scalePosWeight: 1,
            baseScore: 0.5F,
            seed: 0,
            missing: float.NaN,
            numParallelTree: 0,
            importanceType: ImportanceType.Gain,
            device: Device.Cpu,
            validateParameters: false);
    }
}
