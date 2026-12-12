using System;
using System.IO;
using System.Text;
using System.Text.Json;
using Guts.Api.Models.PeriodModels;
using NUnit.Framework;

namespace Guts.Api.Tests.Models.PeriodModels;

[TestFixture]
public class NullableDateTimeJsonConverterTests
{
    private readonly NullableDateTimeJsonConverter _converter = new();

    [Test]
    public void Read_NullTokenAndWhitespaceAndValidDate_ShouldReturnExpectedNullableDateTime()
    {
        Assert.That(ReadJson("null"), Is.Null);
        Assert.That(ReadJson("\"   \""), Is.Null);

        DateTime? parsed = ReadJson("\"2026-09-01T00:00:00Z\"");
        Assert.That(parsed, Is.Not.Null);
        Assert.That(parsed.Value.Year, Is.EqualTo(2026));
    }

    [Test]
    public void Write_NullAndDateValue_ShouldWriteExpectedJson()
    {
        Assert.That(WriteJson(null), Is.EqualTo("null"));
        Assert.That(WriteJson(new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc)), Does.Contain("2026-09-01"));
    }

    private DateTime? ReadJson(string json)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        reader.Read();
        return _converter.Read(ref reader, typeof(DateTime?), new JsonSerializerOptions());
    }

    private string WriteJson(DateTime? value)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        _converter.Write(writer, value, new JsonSerializerOptions());
        writer.Flush();
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
