using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stronghold.Server
{
    /// <summary>Wire helpers: the game speaks JSON frames of `{ t, ... }`, numbers are doubles.</summary>
    internal static class Wire
    {
        static readonly JsonSerializerOptions Options = CreateOptions();

        static JsonSerializerOptions CreateOptions()
        {
            var o = new JsonSerializerOptions
            {
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                WriteIndented = false,
            };
            o.Converters.Add(new NonFiniteDoubleConverter());
            o.Converters.Add(new NonFiniteFloatConverter());
            return o;
        }

        public static string Stringify(object msg) => JsonSerializer.Serialize(msg, Options);

        public static Dictionary<string, object> Parse(string text)
            => Stronghold.Sim.Json.Parse(text) as Dictionary<string, object>;

        public static object Get(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? v : null;

        public static string Str(object v) => v as string;

        public static double Num(object v, double fallback = 0)
            => v is double d ? d : v is int i ? i : double.TryParse(Convert.ToString(v), out var parsed) ? parsed : fallback;

        public static bool Truthy(object v) => Stronghold.Sim.Json.Truthy(v);

        /// <summary>JS `Number#toString` 的指数写法：小写 e、指数不带前导零（`4.5e-13` / `1e+21`）。</summary>
        internal static string JsNumberText(double value)
        {
            string s = value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            int e = s.IndexOf('E');
            if (e < 0) return s;
            string mant = s.Substring(0, e);
            string exp = s.Substring(e + 1);
            bool plus = exp.StartsWith("+", StringComparison.Ordinal);
            if (plus || exp.StartsWith("-", StringComparison.Ordinal)) exp = exp.Substring(1);
            exp = exp.TrimStart('0');
            if (exp.Length == 0) exp = "0";
            return mant + "e" + (plus ? "+" : "-") + exp;
        }

        sealed class NonFiniteDoubleConverter : JsonConverter<double>
        {
            public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
                => reader.GetDouble();
            public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            {
                if (double.IsNaN(value) || double.IsInfinity(value)) writer.WriteNullValue();
                else writer.WriteRawValue(JsNumberText(value), skipInputValidation: true);
            }
        }

        sealed class NonFiniteFloatConverter : JsonConverter<float>
        {
            public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
                => reader.GetSingle();
            public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options)
            {
                if (float.IsNaN(value) || float.IsInfinity(value)) writer.WriteNullValue();
                else writer.WriteRawValue(JsNumberText(value), skipInputValidation: true);
            }
        }
    }
}
