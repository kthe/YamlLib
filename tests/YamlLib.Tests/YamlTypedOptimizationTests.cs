using System.Reflection;

namespace YamlLib.Tests;

public sealed class YamlTypedOptimizationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TypedMembersRoundTripBoundariesAndNullableValues(bool omitNulls)
    {
        var yaml = new YamlSerializer(new YamlSerializerOptions { OmitNullValues = omitNulls });
        var value = new Scalars
        {
            SignedByte = sbyte.MinValue,
            Byte = byte.MaxValue,
            Short = short.MinValue,
            UShort = ushort.MaxValue,
            Int = int.MinValue,
            UInt = uint.MaxValue,
            Long = long.MinValue,
            ULong = ulong.MaxValue,
            Float = float.NegativeInfinity,
            Double = double.NaN,
            Decimal = decimal.MaxValue,
            Flag = true,
            Optional = 42,
            Empty = null,
            Text = "日本語 café : #\nquoted ' and \"\\\t",
        };
        var text = yaml.Serialize(value);
        Assert.Equivalent(value, yaml.Deserialize<Scalars>(text));
        Assert.Equal(!omitNulls, text.Contains("empty:"));
        Assert.Equal("'true': 0\n", yaml.Serialize(new OddName()));
        Assert.Equivalent(new ValueFields { Count = 7, Enabled = true },
            yaml.Deserialize<ValueFields>(yaml.Serialize(new ValueFields { Count = 7, Enabled = true })));
    }

    [Theory]
    [InlineData("signedByte: 128")]
    [InlineData("byte: -1")]
    [InlineData("short: -32769")]
    [InlineData("uShort: 65536")]
    [InlineData("uShort: 0x10000")]
    [InlineData("int: 2147483648")]
    [InlineData("uInt: 4294967296")]
    [InlineData("long: 9223372036854775808")]
    [InlineData("uLong: -1")]
    [InlineData("flag: yes")]
    [InlineData("optional: bad")]
    [InlineData("decimal: .inf")]
    public void TypedParsingKeepsInvalidConversionsAsErrors(string text)
    {
        var error = Assert.Throws<YamlException>(() => new YamlSerializer().Deserialize<Scalars>(text));
        Assert.Contains("Cannot convert", error.Message);
    }

    /// <summary>Hexadecimal unsigned values remain positive across the signed 16-bit boundary.</summary>
    /// <param name="text">YAML hexadecimal integer.</param>
    /// <param name="expected">Expected unsigned value.</param>
    [Theory]
    [InlineData("0x8000", 32768)]
    [InlineData("0xFFFF", 65535)]
    public void ParsesUnsignedHexadecimalBoundaries(string text, ushort expected)
    {
        var serializer = new YamlSerializer();
        var value = serializer.Deserialize<Scalars>($"uShort: {text}")!;
        Assert.Equal(expected, value.UShort);
    }

    [Fact]
    public void AnchoredTaggedQuotedAndNullableValuesKeepTheirSemantics()
    {
        var yaml = new YamlSerializer();
        var result = yaml.Deserialize<Scalars>("int: &n 0x2A\noptional: *n\nlong: !!int 0o17\nflag: 'true'\nempty: ~\ntext: 'null'\n")!;
        Assert.Equal(42, result.Int);
        Assert.Equal(42, result.Optional);
        Assert.Equal(15, result.Long);
        Assert.True(result.Flag);
        Assert.Null(result.Empty);
        Assert.Equal("null", result.Text);
        Assert.Throws<YamlException>(() => yaml.Deserialize<Scalars>("int: 1\nint: 2"));
        Assert.Throws<YamlException>(() => yaml.Deserialize<Scalars>("int: 1\nunknown: 2"));
    }

    [Fact]
    public void WideObjectsDetectDuplicatesAcrossTheBitMaskBoundary()
    {
        var text = string.Join("\n", Enumerable.Range(0, 70).Select(i => $"p{i:00}: {i}"));
        var yaml = new YamlSerializer();
        for (var i = 0; i < 20; i++)
        {
            var value = yaml.Deserialize<Wide>(text)!;
            Assert.Equal(0, value.P00);
            Assert.Equal(64, value.P64);
            Assert.Equal(69, value.P69);
        }
        Assert.Throws<YamlException>(() => yaml.Deserialize<Wide>(text + "\np64: 999"));
    }

    [Fact]
    public void ReaderHandlesEmptyDocumentsAndResetsAnchorScope()
    {
        var yaml = new YamlSerializer();
        var values = yaml.DeserializeAll<Scalars>("---\n---\nint: &n 7\noptional: *n\n---\nnull\n---\nint: 9\n");
        Assert.Equal(4, values.Count);
        Assert.Null(values[0]);
        Assert.Equal(7, values[1]!.Optional);
        Assert.Null(values[2]);
        Assert.Equal(9, values[3]!.Int);
        Assert.Throws<YamlException>(() => yaml.DeserializeAll<Scalars>("int: &n 1\n---\nint: *n"));
        Assert.Throws<YamlException>(() => yaml.Deserialize<Dictionary<string, object>>("a: &a {b: *a}"));
    }

    [Fact]
    public void WriterRecoversAfterThrowingGettersAndReentrantCalls()
    {
        var yaml = new YamlSerializer();
        Assert.Throws<InvalidOperationException>(() => yaml.Serialize(new ThrowingGetter()));
        Assert.Equal("value: clean\n", yaml.Serialize(new TextValue { Value = "clean" }));
        var nested = new Reentrant { Serializer = yaml };
        var result = yaml.Deserialize<TextValue>(yaml.Serialize(nested))!;
        Assert.Equal("value: inner\n", result.Value);
        Assert.Equal(1, nested.Calls);
        Assert.Equal("value: after\n", yaml.Serialize(new TextValue { Value = "after" }));
    }

    [Fact]
    public void ReturningPooledWriterClearsAllUsedCharacterBuffers()
    {
        var writer = YamlWriter.RentStringWriter();
        writer.WriteStartSequence();
        for (var i = 0; i < 200; i++)
        {
            writer.WriteStringValue(new string('s', 100));
        }

        writer.WriteEndSequence();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        T Field<T>(string name) => (T)typeof(YamlWriter).GetField(name, flags)!.GetValue(writer)!;
        var parts = new List<(char[] Buffer, int Used)> { (Field<char[]>("buffer"), Field<int>("length")) };
        var chunks = Field<char[][]>("chunks");
        var lengths = Field<int[]>("chunkLengths");
        for (var i = 0; i < Field<int>("chunkCount"); i++)
        {
            parts.Add((chunks[i], lengths[i]));
        }

        YamlWriter.ReturnStringWriter(writer);
        Assert.All(parts, part => Assert.All(part.Buffer.Take(part.Used), value => Assert.Equal('\0', value)));
    }

    public sealed class Scalars
    {
        public sbyte SignedByte
        {
            get; set;
        }
        public byte Byte
        {
            get; set;
        }
        public short Short
        {
            get; set;
        }
        public ushort UShort
        {
            get; set;
        }
        public int Int
        {
            get; set;
        }
        public uint UInt
        {
            get; set;
        }
        public long Long
        {
            get; set;
        }
        public ulong ULong
        {
            get; set;
        }
        public float Float
        {
            get; set;
        }
        public double Double
        {
            get; set;
        }
        public decimal Decimal
        {
            get; set;
        }
        public bool Flag
        {
            get; set;
        }
        public int? Optional
        {
            get; set;
        }
        public bool? Empty
        {
            get; set;
        }
        public string? Text
        {
            get; set;
        }
    }

    public sealed class OddName
    {
        [YamlPropertyName("true")]
        public int Count
        {
            get; set;
        }
    }
    public struct ValueFields
    {
        public int Count; public bool Enabled;
    }
    public sealed class TextValue
    {
        public string Value { get; set; } = "";
    }
    public sealed class ThrowingGetter
    {
        public string Before { get; } = "secret";
        private readonly InvalidOperationException failure = new("getter failed");
        public int Broken
        {
            get
            {
                throw failure;
            }
        }
    }
    public sealed class Reentrant
    {
        [YamlIgnore] public YamlSerializer Serializer { get; set; } = null!;
        [YamlIgnore]
        public int Calls
        {
            get; private set;
        }
        public string Value
        {
            get
            {
                Calls++;
                return Serializer.Serialize(new TextValue { Value = "inner" });
            }
        }
    }

    public sealed class Wide
    {
        public int P00
        {
            get; set;
        }
        public int P01
        {
            get; set;
        }
        public int P02
        {
            get; set;
        }
        public int P03
        {
            get; set;
        }
        public int P04
        {
            get; set;
        }
        public int P05
        {
            get; set;
        }
        public int P06
        {
            get; set;
        }
        public int P07
        {
            get; set;
        }
        public int P08
        {
            get; set;
        }
        public int P09
        {
            get; set;
        }
        public int P10
        {
            get; set;
        }
        public int P11
        {
            get; set;
        }
        public int P12
        {
            get; set;
        }
        public int P13
        {
            get; set;
        }
        public int P14
        {
            get; set;
        }
        public int P15
        {
            get; set;
        }
        public int P16
        {
            get; set;
        }
        public int P17
        {
            get; set;
        }
        public int P18
        {
            get; set;
        }
        public int P19
        {
            get; set;
        }
        public int P20
        {
            get; set;
        }
        public int P21
        {
            get; set;
        }
        public int P22
        {
            get; set;
        }
        public int P23
        {
            get; set;
        }
        public int P24
        {
            get; set;
        }
        public int P25
        {
            get; set;
        }
        public int P26
        {
            get; set;
        }
        public int P27
        {
            get; set;
        }
        public int P28
        {
            get; set;
        }
        public int P29
        {
            get; set;
        }
        public int P30
        {
            get; set;
        }
        public int P31
        {
            get; set;
        }
        public int P32
        {
            get; set;
        }
        public int P33
        {
            get; set;
        }
        public int P34
        {
            get; set;
        }
        public int P35
        {
            get; set;
        }
        public int P36
        {
            get; set;
        }
        public int P37
        {
            get; set;
        }
        public int P38
        {
            get; set;
        }
        public int P39
        {
            get; set;
        }
        public int P40
        {
            get; set;
        }
        public int P41
        {
            get; set;
        }
        public int P42
        {
            get; set;
        }
        public int P43
        {
            get; set;
        }
        public int P44
        {
            get; set;
        }
        public int P45
        {
            get; set;
        }
        public int P46
        {
            get; set;
        }
        public int P47
        {
            get; set;
        }
        public int P48
        {
            get; set;
        }
        public int P49
        {
            get; set;
        }
        public int P50
        {
            get; set;
        }
        public int P51
        {
            get; set;
        }
        public int P52
        {
            get; set;
        }
        public int P53
        {
            get; set;
        }
        public int P54
        {
            get; set;
        }
        public int P55
        {
            get; set;
        }
        public int P56
        {
            get; set;
        }
        public int P57
        {
            get; set;
        }
        public int P58
        {
            get; set;
        }
        public int P59
        {
            get; set;
        }
        public int P60
        {
            get; set;
        }
        public int P61
        {
            get; set;
        }
        public int P62
        {
            get; set;
        }
        public int P63
        {
            get; set;
        }
        public int P64
        {
            get; set;
        }
        public int P65
        {
            get; set;
        }
        public int P66
        {
            get; set;
        }
        public int P67
        {
            get; set;
        }
        public int P68
        {
            get; set;
        }
        public int P69
        {
            get; set;
        }
    }
}
