# Security policy

## Reporting a vulnerability

Do not open a public issue for a suspected vulnerability. Use GitHub private
vulnerability reporting for this repository once the owner has enabled it in the
repository security settings. Until that hosted setting is enabled, do not post
sensitive details publicly; open only a non-sensitive request for a private contact
channel if the owner has not published one. Include affected versions, a minimal
reproduction, impact, and any suggested mitigation in the private report.
Maintainers will use the private advisory to communicate status, coordinate a fix,
and agree on disclosure timing. No response-time SLA is currently offered.

Preview versions receive security fixes on a best-effort basis. Stable-version
support commitments will be documented before the first stable release.

## Untrusted YAML

YamlForge does not execute YAML tags or instantiate tag-selected CLR types. It still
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

The SharpFuzz harness is in `fuzz/YamlForge.Fuzz`. It exercises the DOM parser and
accepts malformed YAML as an expected `YamlException`; crashes, hangs, and other
exceptions are findings.

```bash
dotnet tool install --global SharpFuzz.CommandLine
dotnet build fuzz/YamlForge.Fuzz/YamlForge.Fuzz.csproj -c Release
sharpfuzz fuzz/YamlForge.Fuzz/bin/Release/net11.0/YamlForge.Fuzz.dll
afl-fuzz -i fuzz/seeds -o fuzz/findings -- \
  dotnet fuzz/YamlForge.Fuzz/bin/Release/net11.0/YamlForge.Fuzz.dll @@
```

Install AFL++ separately and run on Linux. No fuzzing duration or coverage level is
claimed by this repository until a run log is published.
