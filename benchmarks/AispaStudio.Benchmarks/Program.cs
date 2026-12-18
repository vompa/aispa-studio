using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using AispaStudio.Contracts;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

namespace AispaStudio.Benchmarks;

internal static class Program
{
    private static void Main(string[] args) => BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}

[JsonSerializable(typeof(CalendarDay))]
[JsonSerializable(typeof(List<CustomerDto>))]
[JsonSerializable(typeof(ManagementReportDto))]
internal sealed partial class ApiJsonContext : JsonSerializerContext;

/// <summary>Kontext mit den Optionen der API als eigenen Optionen: nur so nutzt STJ beim Serialisieren den erzeugten Fast Path.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, NumberHandling = JsonNumberHandling.Strict, UseStringEnumConverter = true)]
[JsonSerializable(typeof(CalendarDay))]
[JsonSerializable(typeof(List<CustomerDto>))]
[JsonSerializable(typeof(ManagementReportDto))]
internal sealed partial class FastPathJsonContext : JsonSerializerContext;

public enum Writer { Reflection, SourceGeneratorFastPath }

/// <summary>Nur Serialisieren, mit dem Kontext selbst statt als Resolver in fremden Optionen. Beim Deserialisieren gibt es keinen Fast Path.</summary>
[MemoryDiagnoser]
public class FastPathBenchmark
{
    private JsonTypeInfo _info = null!;
    private object _value = null!;

    [ParamsAllValues]
    public Payload Payload { get; set; }

    [ParamsAllValues]
    public Writer Writer { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var (file, type) = Fixtures.Of(Payload);
        JsonTypeInfo generated = FastPathJsonContext.Default.GetTypeInfo(type)!;
        _info = Writer == Writer.SourceGeneratorFastPath
            ? generated
            : new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                NumberHandling = JsonNumberHandling.Strict,
                Converters = { new JsonStringEnumConverter() },
                TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
            }.GetTypeInfo(type);
        _value = JsonSerializer.Deserialize(Fixtures.Read(file), _info)!;
    }

    [Benchmark]
    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(_value, _info);
}

/// <summary>Stufe der Antwortkompression (ADR 0124): Zeit hier, die Größe gibt der Aufbau je Fall aus.</summary>
[MemoryDiagnoser]
public class CompressionBenchmark
{
    private byte[] _json = null!;

    [ParamsAllValues]
    public Payload Payload { get; set; }

    [Params(CompressionLevel.Fastest, CompressionLevel.Optimal)]
    public CompressionLevel Level { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _json = Fixtures.Read(Fixtures.Of(Payload).File);
        Console.WriteLine($"// SIZE {Payload} {Level}: {_json.Length} B roh, {Brotli()} B Brotli");
    }

    [Benchmark]
    public long Brotli()
    {
        using var output = new MemoryStream();
        using (var stream = new BrotliStream(output, Level, leaveOpen: true))
        {
            stream.Write(_json);
        }

        return output.Length;
    }
}

internal static class Fixtures
{
    public static (string File, Type Type) Of(Payload payload) => payload switch
    {
        Payload.CalendarDay => ("calendar-day.json", typeof(CalendarDay)),
        Payload.Customers => ("customers.json", typeof(List<CustomerDto>)),
        _ => ("management-report.json", typeof(ManagementReportDto)),
    };

    public static byte[] Read(string file)
    {
        using var stream = typeof(Fixtures).Assembly.GetManifestResourceStream(file)!;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}

public enum Payload { CalendarDay, Customers, ManagementReport }

public enum Resolver { Reflection, SourceGenerator }

/// <summary>Serialisieren mit den Optionen der API (Program.cs), Deserialisieren mit den Optionen des Desktop-Clients (ApiJson.Options).</summary>
[MemoryDiagnoser]
public class SerializerBenchmark
{
    private JsonTypeInfo _server = null!;
    private JsonTypeInfo _client = null!;
    private object _value = null!;
    private byte[] _json = [];

    [ParamsAllValues]
    public Payload Payload { get; set; }

    [ParamsAllValues]
    public Resolver Resolver { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var (file, type) = Fixtures.Of(Payload);
        _json = Fixtures.Read(file);

        IJsonTypeInfoResolver resolver = Resolver == Resolver.SourceGenerator ? ApiJsonContext.Default : new DefaultJsonTypeInfoResolver();
        _server = Options(resolver, JsonNumberHandling.Strict).GetTypeInfo(type);
        _client = Options(resolver, JsonSerializerDefaultsWebNumbers).GetTypeInfo(type);
        _value = JsonSerializer.Deserialize(_json, _client)!;
    }

    [Benchmark]
    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(_value, _server);

    [Benchmark]
    public object? Deserialize() => JsonSerializer.Deserialize(_json, _client);

    private const JsonNumberHandling JsonSerializerDefaultsWebNumbers = JsonNumberHandling.AllowReadingFromString;

    private static JsonSerializerOptions Options(IJsonTypeInfoResolver resolver, JsonNumberHandling numbers) =>
        new(JsonSerializerDefaults.Web)
        {
            NumberHandling = numbers,
            Converters = { new JsonStringEnumConverter() },
            TypeInfoResolver = resolver,
        };
}
