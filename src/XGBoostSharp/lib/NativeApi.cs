using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace XGBoostSharp.Lib;

static class NativeApi
{
    // XGBoost expects literal URI separators (not JSON \u0026 escapes).
    static readonly JsonSerializerOptions ConfigOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    internal static T Initialize<T>(T resource, Action<T> initialize) where T : IDisposable
    {
        var initialized = false;
        try
        {
            initialize(resource);
            initialized = true;
            return resource;
        }
        finally
        {
            if (!initialized) resource.Dispose();
        }
    }

    internal static void ThrowIfError(int status)
    {
        if (status != 0)
        {
            throw new XGBoostException(ReadUtf8(NativeMethods.XGBGetLastError()));
        }
    }

    internal static byte[] SerializeConfig<T>(T config) => Utf8(JsonSerializer.Serialize(config, ConfigOptions));

    internal static byte[] Utf8(string value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        if (value.IndexOf('\0') >= 0) throw new ArgumentException("Embedded null characters are not supported.", nameof(value));
        return Encoding.UTF8.GetBytes(value + '\0');
    }

    internal static string ReadUtf8(IntPtr pointer)
    {
        if (pointer == IntPtr.Zero) throw new InvalidOperationException("Expected a native string.");
        var length = 0;
        while (Marshal.ReadByte(pointer, length) != 0) length = checked(length + 1);
        var bytes = new byte[length];
        Marshal.Copy(pointer, bytes, 0, length);
        return Encoding.UTF8.GetString(bytes);
    }

    internal static string[] ReadStrings(IntPtr pointer, ulong count)
    {
        var strings = new string[checked((int)count)];
        for (var i = 0; i < strings.Length; i++)
        {
            strings[i] = ReadUtf8(Marshal.ReadIntPtr(pointer, checked(i * IntPtr.Size)));
        }
        return strings;
    }

    internal static void WithUtf8Strings(string[] strings, Func<IntPtr[], int> call)
    {
        var pins = new GCHandle[strings.Length];
        var pointers = new IntPtr[strings.Length];
        try
        {
            for (var i = 0; i < strings.Length; i++)
            {
                pins[i] = GCHandle.Alloc(Utf8(strings[i]), GCHandleType.Pinned);
                pointers[i] = pins[i].AddrOfPinnedObject();
            }
            ThrowIfError(call(pointers));
        }
        finally
        {
            foreach (var pin in pins)
            {
                if (pin.IsAllocated) pin.Free();
            }
        }
    }

    internal static long[] ReadShape(IntPtr pointer, ulong dimensions)
    {
        // bst_ulong is 64-bit on every platform. Marshal.Copy has no ulong[] overload.
        var shape = new long[checked((int)dimensions)];
        if (shape.Length != 0) Marshal.Copy(pointer, shape, 0, shape.Length);
        return shape;
    }

    internal static float[] ReadFloats(IntPtr pointer, ulong count)
    {
        var values = new float[checked((int)count)];
        if (values.Length != 0) Marshal.Copy(pointer, values, 0, values.Length);
        return values;
    }
}
