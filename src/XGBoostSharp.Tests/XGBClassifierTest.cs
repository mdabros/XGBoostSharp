using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using XGBoostSharp.Lib;
using static XGBoostSharp.Parameters;

namespace XGBoostSharp.Test;

[TestClass]
public class XGBClassifierTest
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
    public void XGBClassifierTest_CrossValidate_PreservesUndefinedAuc()
    {
        float[][] data = [[0], [1], [2], [3]];
        using var dTrain = new DMatrix(data, [0f, 0f, 0f, 1f]);
        using var sut = new XGBClassifier(nEstimators: 1, nThread: 1);

        var result = sut.CrossValidate(dTrain, nFold: 2, metrics: ["auc", "logloss"]).Single();

        Assert.IsTrue(double.IsNaN(result.TestMean["test-auc"]));
        Assert.IsTrue(double.IsNaN(result.TestStd["test-auc"]));
        Assert.IsTrue(double.IsFinite(result.TestMean["test-logloss"]));
    }

    [TestMethod]
    public void XGBClassifierTest_Predict()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        var actual = sut.Predict(dataTest);
        var expected = TestUtils.ExpectedClassifierPredictions;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictRaw_Multi_Label()
    {
        var dataTrain = TestUtils.DataTrainMultiLabel;
        var labelsTrain = TestUtils.LabelsTrainMultiLabel;

        var sut = CreateSut(learningRate: 0.3f, objective: Objective.Multi.Softmax, numClass: 3);
        sut.Fit(dataTrain, labelsTrain);

        float[] expected = [0, 0, 1, 1, 2, 2];
        var actual = sut.PredictRaw(dataTrain);

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictProbability()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        var actual = sut.PredictProbability(dataTest);
        var expected = TestUtils.ExpectedClassifierProbabilityPredictions;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictProbability_Multi_Label()
    {
        var dataTrain = TestUtils.DataTrainMultiLabel;
        var labelsTrain = TestUtils.LabelsTrainMultiLabel;

        var sut = CreateSut(learningRate: 0.3f, objective: Objective.Multi.Softprob, numClass: 3);
        sut.Fit(dataTrain, labelsTrain);

        float[][] expected =
        [
            [0.568468571f, 0.215765715f, 0.215765715f],
            [0.568468571f, 0.215765715f, 0.215765715f],
            [0.215765715f, 0.568468571f, 0.215765715f],
            [0.215765715f, 0.568468571f, 0.215765715f],
            [0.215765715f, 0.215765715f, 0.568468571f],
            [0.215765715f, 0.215765715f, 0.568468571f],
        ];
        var actual = sut.PredictProbability(dataTrain);

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_SaveAndLoad()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        var expected = sut.PredictProbability(dataTest);
        sut.SaveModelToFile(TEST_FILE);

        var sutLoaded = XGBClassifier.LoadFromFile(TEST_FILE);
        var actual = sutLoaded.PredictProbability(dataTest);

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow(ModelFormat.Json)]
    [DataRow(ModelFormat.Ubj)]
    public void XGBClassifierTest_SaveAndLoadRaw(string format)
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        var expected = sut.PredictProbability(dataTest);
        var savedData = sut.SaveModelToByteArray(format);

        var sutLoaded = XGBClassifier.LoadFromByteArray(savedData);
        var actual = sutLoaded.PredictProbability(dataTest);

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_SaveAndLoadWithParameters()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut(nEstimators: 50, maxDepth: 10, learningRate: 0.01f);
        sut.Fit(dataTrain, labelsTrain);

        var expected = sut.PredictProbability(dataTest);
        sut.SaveModelToFile(TEST_FILE);

        using var sutLoaded = XGBClassifier.LoadFromFile(TEST_FILE);
        var actual = sutLoaded.PredictProbability(dataTest);

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_UsingDMatrixDirectly()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        using var dMatrixTrain = new DMatrix(dataTrain, labelsTrain);
        sut.Fit(dMatrixTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var actual = sut.PredictProbability(dMatrixTest);
        var expected = TestUtils.ExpectedClassifierProbabilityPredictions;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictionContributions()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        using var dMatrixTrain = new DMatrix(dataTrain, labelsTrain);
        sut.Fit(dMatrixTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var predictionContributions = sut.Predict(dMatrixTest, predContribs: true);
        var predictedProbabilities = sut.PredictProbability(dMatrixTest);

        static float AggregateProbability(float[] values)
        {
            // In a binary classification problem, the raw margin is transformed
            // into a probability using the logistic function.
            return 1f / (1f + (float)Math.Exp(-values.Sum()));
        }

        // We want to check that the sum of the contributions(contributions +
        // last column, which is bias) is equal to the prediction.
        var actual = TestUtils.AggregateColumns(predictionContributions,
            AggregateProbability);
        var expected = predictedProbabilities.Select(x => x[1]).ToArray();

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
        var predictionContributions = sut.Predict(dMatrixTest, predContribs: true, approxContribs: true);
        var predictedProbabilities = sut.PredictProbability(dMatrixTest);

        Assert.AreEqual(2, predictionContributions.Rank);

        static float AggregateProbability(float[] values)
        {
            // In a binary classification problem, the raw margin is transformed
            // into a probability using the logistic function.
            return 1f / (1f + (float)Math.Exp(-values.Sum()));
        }

        // We want to check that the sum of the contributions(contributions +
        // last column, which is bias) is equal to the prediction.
        var actual = TestUtils.AggregateColumns(predictionContributions,
            AggregateProbability);
        var expected = predictedProbabilities.Select(x => x[1]).ToArray();

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictionInteractions()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var predictionInteractions = sut.Predict(dMatrixTest, predInteractions: true);
        var predictedProbabilities = sut.PredictProbability(dMatrixTest);

        Assert.AreEqual(3, predictionInteractions.Rank);

        static float AggregateProbability(float[] values)
        {
            // In a binary classification problem, the raw margin is transformed
            // into a probability using the logistic function.
            return 1f / (1f + (float)Math.Exp(-values.Sum()));
        }

        var actual = TestUtils.AggregateColumns(predictionInteractions,
            AggregateProbability);
        var expected = predictedProbabilities.Select(x => x[1]).ToArray();

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictionLeaf()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var actualLeafs = sut.Predict(dMatrixTest, predLeaf: true);

        Assert.AreEqual(2, actualLeafs.Rank);

        var expected = TestUtils.ExpectedClassifierPredictionLeafs;

        var actual = TestUtils.AggregateColumns(actualLeafs,
            floats => floats.Sum());

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictWithStrictShape()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var predictionResult = sut.Predict(dMatrixTest, strictShape: true);

        var expected = TestUtils.ExpectedClassifierPredictions;

        Assert.AreEqual(2, predictionResult.Rank);

        var flattenedActual = TestUtils.FlattenArray(predictionResult);
        var actual = flattenedActual.Select(v => v > 0.5f ? 1f : 0f).ToArray();
        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictWithOutputMargin()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;
        var dataTest = TestUtils.DataTest;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        using var dMatrixTest = new DMatrix(dataTest);
        var predictionResult = sut.Predict(dMatrixTest, outputMargin: true, strictShape: true);

        var expected = TestUtils.ExpectedClassifierPredictionsWithOutputMargin;

        Assert.AreEqual(2, predictionResult.Rank);

        var actual = TestUtils.FlattenArray(predictionResult);
        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictMultiOutput()
    {
        var dataTrain = TestUtils.DataTrainMultiOutput;
        var labelsTrain = TestUtils.LabelsTrainMultiOutputBinary;

        using var sut = CreateSut();
        using var dMatrixTrain = new DMatrix(dataTrain, labelsTrain);
        sut.Fit(dMatrixTrain);

        using var dMatrixTest = new DMatrix(dataTrain);
        var actual = sut.PredictMultiOutput(dMatrixTest);
        var expected = TestUtils.ExpectedMultiOutputClassifierPredictions;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictMultiOutput_UsingDMatrixDirectly()
    {
        var dataTrain = TestUtils.DataTrainMultiOutput;
        var labelsTrain = TestUtils.LabelsTrainMultiOutputBinary;

        using var sut = CreateSut();
        using var dMatrixTrain = new DMatrix(dataTrain, labelsTrain);
        sut.Fit(dMatrixTrain);

        using var dMatrixTest = new DMatrix(dataTrain);
        var actual = sut.PredictMultiOutput(dMatrixTest);
        var expected = TestUtils.ExpectedMultiOutputClassifierPredictions;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictProbabilityMultiOutput()
    {
        var dataTrain = TestUtils.DataTrainMultiOutput;
        var labelsTrain = TestUtils.LabelsTrainMultiOutputBinary;

        using var sut = CreateSut();
        sut.Fit(dataTrain, labelsTrain);

        var actual = sut.PredictProbabilityMultiOutput(dataTrain);

        TestUtils.AssertAreEqual(TestUtils.ExpectedMultiOutputClassifierProbabilities, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_PredictProbabilityMultiOutput_MultiOutputTreeStrategy()
    {
        var dataTrain = TestUtils.DataTrainMultiOutput;
        var labelsTrain = TestUtils.LabelsTrainMultiOutputBinary;

        using var sut = new XGBClassifier(nEstimators: 50, maxDepth: 3, learningRate: 0.3f,
            objective: Objective.Binary.Logistic,
            treeMethod: TreeMethod.Hist,
            multiStrategy: MultiStrategy.MultiOutputTree);
        sut.Fit(dataTrain, labelsTrain);

        var actual = sut.PredictProbabilityMultiOutput(dataTrain);

        TestUtils.AssertAreEqual(TestUtils.ExpectedMultiOutputClassifierProbabilities_MultiOutputTree, actual);
    }

    [TestMethod]
    public void XGBClassifierTest_DumpModelEx()
    {
        var dataTrain = TestUtils.DataTrain;
        var labelsTrain = TestUtils.LabelsTrain;

        using var sut = CreateSut(nEstimators: 3, maxDepth: 1);
        sut.Fit(dataTrain, labelsTrain);

        var actual = sut.DumpModelEx();
        var expected = TestUtils.ExpectedClassifierModelDump;

        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow(ImportanceType.Weight, new[] { 44f, 445f, 74f })]
    [DataRow(ImportanceType.Gain, new[] { 10.73017f, 2.07062745f, 2.41420126f })]
    [DataRow(ImportanceType.Cover, new[] { 97.0292f, 93.3664856f, 102.020782f })]
    [DataRow(ImportanceType.TotalGain, new[] { 472.127472f, 921.42926f, 178.6509f })]
    [DataRow(ImportanceType.TotalCover, new[] { 4269.28467f, 41548.0859f, 7549.538f })]
    public void XGBClassifierTest_GetFeatureImportance(string importanceType, float[] featureImportances)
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

    // Specify all hyperparameters to make tests independant of changing
    // defaults.
    static XGBClassifier CreateSut(int nEstimators = 100,
        int maxDepth = 3, float learningRate = 0.1f,
        string objective = Objective.Binary.Logistic, int numClass = 1)
    {
        return new XGBClassifier(
            nEstimators,
            maxDepth,
            maxLeaves: 0,
            maxBin: 256,
            growPolicy: GrowPolicy.DepthWise,
            learningRate,
            verbosity: 0,
            objective,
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
            validateParameters: false,
            numClass);
    }
}
