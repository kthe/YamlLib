# Security policy

## Reporting a vulnerability

Do not open a public issue for a suspected vulnerability. Use GitHub private
vulnerability reporting for this repository. Include affected versions, a minimal
reproduction, impact, and any suggested mitigation. Maintainers aim to acknowledge
reports within 3 business days, provide an initial assessment within 7 business
days, and coordinate disclosure after a fix is available.

Preview versions receive security fixes on a best-effort basis. Once a stable major
version is published, the current stable major and the immediately previous stable
major receive security fixes.

## Untrusted YAML

YamlLib does not execute YAML tags or instantiate tag-selected CLR types. It still
processes attacker-controlled text and can consume CPU and memory.

- Bound request/file bytes before decoding. Parser limits count UTF-16 characters,
  not encoded bytes.
- Keep `YamlParser`/`YamlNode` `maxDepth` and `maxInputLength`,
  `YamlSerializerOptions.MaxDepth`/`MaxInputLength`, and
  `YamlConfigurationSource.MaxInputLength` at the lowest practical values.
- Apply cancellation and timeouts at the caller boundary; parsing is synchronous.
- Do not enable configuration reload from attacker-writable directories.
- Treat aliases as shared object identity. Serialization rejects cycles, but large
  repeated structures can still be expensive.
- Validate the deserialized object against application rules before use.

Limit failures are explicit `YamlException`/`FormatException` failures. They do not
truncate or partially accept a document.

## Fuzzing

The SharpFuzz harness is in `fuzz/YamlLib.Fuzz`. It exercises the DOM parser and
accepts malformed YAML as an expected `YamlException`; crashes, hangs, and other
exceptions are findings.

```bash
dotnet tool install --global SharpFuzz.CommandLine
dotnet build fuzz/YamlLib.Fuzz/YamlLib.Fuzz.csproj -c Release
sharpfuzz fuzz/YamlLib.Fuzz/bin/Release/net11.0/YamlLib.Fuzz.dll
afl-fuzz -i fuzz/seeds -o fuzz/findings -- \
  dotnet fuzz/YamlLib.Fuzz/bin/Release/net11.0/YamlLib.Fuzz.dll @@
```

Install AFL++ separately and run on Linux. No fuzzing duration or coverage level is
claimed by this repository until a run log is published.
