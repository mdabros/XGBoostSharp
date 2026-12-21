using System;
using System.Text.Json;
using XGBoostSharp.Lib;

namespace XGBoostSharp;

/// <summary>Reports the loaded <see href="https://xgboost.readthedocs.io/en/stable/dev/c__api_8h.html">XGBoost native library</see>.</summary>
public static class XGBoostRuntime
{
    static readonly Lazy<XGBoostBuildInfo> NativeBuild = new(ReadBuildInfo);

    /// <summary>Gets the native library version, independent of the NuGet package version.</summary>
    public static Version Version
    {
        get
        {
            NativeMethods.XGBoostVersion(out var major, out var minor, out var patch);
            return new Version(major, minor, patch);
        }
    }

    /// <summary>Gets the compilation options reported by the loaded library.</summary>
    public static XGBoostBuildInfo BuildInfo => NativeBuild.Value;

    static XGBoostBuildInfo ReadBuildInfo()
    {
        NativeApi.ThrowIfError(NativeMethods.XGBuildInfo(out var result));
        return new XGBoostBuildInfo(NativeApi.ReadUtf8(result));
    }
}

/// <summary>Native build settings reported by XGBuildInfo.</summary>
public sealed class XGBoostBuildInfo
{
    internal XGBoostBuildInfo(string json)
    {
        Json = json;
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        UseCuda = root.GetProperty("USE_CUDA").GetBoolean();
        UseOpenMP = root.GetProperty("USE_OPENMP").GetBoolean();
    }

    /// <summary>Whether CUDA was compiled in, not whether a GPU is available.</summary>
    public bool UseCuda { get; }

    /// <summary>Whether OpenMP was compiled in.</summary>
    public bool UseOpenMP { get; }

    /// <summary>All build settings, including platform-specific fields, as JSON.</summary>
    public string Json { get; }
}
