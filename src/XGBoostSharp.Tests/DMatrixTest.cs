using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using XGBoostSharp.Lib;

namespace XGBoostSharp.Test;

[TestClass]
public class DMatrixTest
{
    readonly float[][] m_dataTrain = [[1, 2, 3, 4]];
    readonly float[] m_labelsTrain = [1];

    [TestMethod]
    public void DMatrix_GetLabelAfterDisposal_ThrowsObjectDisposedException()
    {
        var matrix = new DMatrix(m_dataTrain, m_labelsTrain);
        matrix.Dispose();

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = matrix.Label);
    }

    [TestMethod]
    public void Booster_UpdateAfterDisposal_ThrowsObjectDisposedException()
    {
        using var matrix = new DMatrix(m_dataTrain, m_labelsTrain);
        var booster = new Booster(matrix);
        booster.Dispose();

        Assert.ThrowsExactly<ObjectDisposedException>(() => booster.Update(matrix, 0));
    }

    [TestMethod]
    public void DMatrix_RejectsFlatBufferWithMismatchedDimensions()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => new DMatrix([1f, 2f, 3f], 1, 2));

        Assert.AreEqual("data1D", exception.ParamName);
    }

    [TestMethod]
    public void DMatrix_RejectsRaggedFeatures()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => new DMatrix([[1f, 2f], [3f], [4f, 5f, 6f]]));

        Assert.AreEqual("data", exception.ParamName);
    }

    [TestMethod]
    public void DMatrix_RejectsMalformedRowsBeforeCalculatingBufferSize()
    {
        var data = new float[65536][];
        data[0] = new float[32768];

        var exception = Assert.ThrowsExactly<ArgumentException>(() => new DMatrix(data));

        Assert.AreEqual("data", exception.ParamName);
    }

    [TestMethod]
    public void DMatrix_RejectsMultiOutputLabelsWithoutOneRowPerSample()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => new DMatrix([[1f], [2f]], [[0f, 1f]]));

        Assert.AreEqual("labels", exception.ParamName);
    }

    [TestMethod]
    public void DMatrix_RejectsLabelCountThatDoesNotMatchSampleCount()
    {
        using var matrix = new DMatrix([[1f], [2f]]);

        var exception = Assert.ThrowsExactly<ArgumentException>(() => matrix.Label = [1f]);

        Assert.AreEqual("value", exception.ParamName);
    }

    [TestMethod]
    public void DMatrix_SetFeatureNames()
    {
        string[] featureNames = ["f1", "caf\u00e9", "\u6771\u4eac", "\U0001F331"];

        using var sut = new DMatrix(m_dataTrain, m_labelsTrain);
        sut.SetFeatureNames(featureNames);

        var featureNamesFromDMatrix = sut.GetFeatureNames();
        TestUtils.AssertAreEqual(featureNames, featureNamesFromDMatrix);
    }

    [TestMethod]
    public void DMatrix_SetFeatureTypes()
    {
        string[] featureTypes = [FeatureType.Categorical,
            FeatureType.Float,
            FeatureType.Integer,
            FeatureType.Boolean,];

        var sut = new DMatrix(m_dataTrain, m_labelsTrain);
        sut.SetFeatureTypes(featureTypes);

        var featureTypesFromDMatrix = sut.GetFeatureTypes();
        TestUtils.AssertAreEqual(featureTypes, featureTypesFromDMatrix);
    }

    [TestMethod]
    public void DMatrix_GetAndSetLabel()
    {
        var sut = new DMatrix(m_dataTrain, m_labelsTrain);
        var expected = new float[] { 0, 1, 0, 1 };
        sut.Label = expected;

        var actual = sut.Label;
        TestUtils.AssertAreEqual(expected, actual);
    }

    [TestMethod]
    public void DMatrix_FromCsvFile_LoadsMatrixWithLabel()
    {
        using var sut = DMatrix.FromCsvFile("TestData/test.csv");

        // CSV format does not embed labels, so assign one explicitly
        sut.Label = [1f];
        var labels = sut.Label;

        Assert.HasCount(1, labels);
        Assert.AreEqual(1f, labels[0], TestUtils.Delta);
    }

    [TestMethod]
    public void DMatrix_FromCsvFile_WithLabelColumn_LoadsMatrixWithLabel()
    {
        using var sut = DMatrix.FromCsvFile("TestData/test.csv", labelColumn: 0);

        var labels = sut.Label;
        Assert.HasCount(1, labels);
        Assert.AreEqual(1f, labels[0], TestUtils.Delta);
    }

    [TestMethod]
    public void DMatrix_FromLibSvmFile_LoadsMatrixWithLabel()
    {
        using var sut = DMatrix.FromLibSvmFile("TestData/test.libsvm");

        var labels = sut.Label;
        Assert.HasCount(1, labels);
        Assert.AreEqual(1f, labels[0], TestUtils.Delta);
    }
}
