using System;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace XGBoostSharp.Test;

[TestClass]
public class XGBoostRuntimeTest
{
    [TestMethod]
    public void XGBoostRuntime_ReportsPackagedLibraryAndBuildFlags()
    {
        Assert.AreEqual(new Version(3, 5, 0), XGBoostRuntime.Version);
        var build = XGBoostRuntime.BuildInfo;
        using var info = JsonDocument.Parse(build.Json);
        Assert.AreEqual(info.RootElement.GetProperty("USE_CUDA").GetBoolean(), build.UseCuda);
        Assert.AreEqual(info.RootElement.GetProperty("USE_OPENMP").GetBoolean(), build.UseOpenMP);
    }
}
