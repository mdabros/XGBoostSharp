using System;

namespace XGBoostSharp;

/// <summary>Reports an error returned by the native XGBoost library.</summary>
public sealed class XGBoostException : Exception
{
    /// <summary>Creates an exception with the native error message.</summary>
    public XGBoostException(string message) : base(message) { }
}
