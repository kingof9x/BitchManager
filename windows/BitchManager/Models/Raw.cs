using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BitchManager.Models;

/// <summary>Swift-style raw value for an enum case (the string or number the Mac app stores and shows).</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class RawAttribute : Attribute
{
    public string Value { get; }
    public RawAttribute(string value) => Value = value;
}

public static class Raw
{
    private static readonly Dictionary<Type, Dictionary<object, string>> ToRaw = new();
    private static readonly Dictionary<Type, Dictionary<string, object>> FromRaw = new();

    private static void Load(Type t)
    {
        lock (ToRaw)
        {
            if (ToRaw.ContainsKey(t)) return;
            var to = new Dictionary<object, string>();
            var from = new Dictionary<string, object>();
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var v = f.GetValue(null)!;
                var raw = f.GetCustomAttribute<RawAttribute>()?.Value ?? f.Name;
                to[v] = raw;
                from.TryAdd(raw, v);
            }
            ToRaw[t] = to;
            FromRaw[t] = from;
        }
    }

    public static string RawValue<T>(this T value) where T : struct, Enum
    {
        Load(typeof(T));
        return ToRaw[typeof(T)].TryGetValue(value, out var s) ? s : value.ToString();
    }

    public static T? Parse<T>(string? raw) where T : struct, Enum
    {
        if (raw == null) return null;
        Load(typeof(T));
        return FromRaw[typeof(T)].TryGetValue(raw, out var v) ? (T)v : null;
    }

    public static T Parse<T>(string? raw, T fallback) where T : struct, Enum => Parse<T>(raw) ?? fallback;

    public static T[] All<T>() where T : struct, Enum => Enum.GetValues<T>();
}

/// <summary>Serialises enums by their Swift raw value so saved files read like the Mac app's.</summary>
public sealed class RawEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type t) => t.IsEnum && t.GetFields(BindingFlags.Public | BindingFlags.Static).Any(f => f.GetCustomAttribute<RawAttribute>() != null);

    public override JsonConverter CreateConverter(Type t, JsonSerializerOptions o) =>
        (JsonConverter)Activator.CreateInstance(typeof(Conv<>).MakeGenericType(t))!;

    private sealed class Conv<T> : JsonConverter<T> where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
        {
            if (r.TokenType == JsonTokenType.Number)
            {
                var n = r.GetInt64();
                return (T)Enum.ToObject(typeof(T), n);
            }
            var s = r.GetString();
            return Raw.Parse<T>(s) ?? default;
        }

        public override void Write(Utf8JsonWriter w, T v, JsonSerializerOptions o)
        {
            var underlying = Enum.GetUnderlyingType(typeof(T));
            if (underlying == typeof(byte)) w.WriteNumberValue(Convert.ToByte(v));
            else w.WriteStringValue(v.RawValue());
        }
    }
}
