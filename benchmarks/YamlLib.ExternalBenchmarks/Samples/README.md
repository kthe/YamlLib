# External YAML benchmark samples

`RealWorldYamlBenchmarks` runs parse and emit measurements against every `.yml`
file in this directory. Setup verifies that YamlLib and YamlDotNet produce matching
semantic fingerprints and that both writers round-trip each sample. Each file is
kept separate so the report shows its name and byte size can be matched to the raw
input.

## Sources and notices

- `azure-pipelines-*.yml` are adapted examples based on the Microsoft Azure Pipelines
  starter and .NET pipeline templates and the official pipeline documentation:
  [template repository](https://github.com/microsoft/azure-pipelines-yaml/tree/master/templates),
  [pipeline templates documentation](https://learn.microsoft.com/azure/devops/pipelines/process/templates),
  and [.NET pipeline documentation](https://learn.microsoft.com/azure/devops/pipelines/ecosystems/dotnet-core).
- `k8s-*.yml` are adapted from examples in the [Kubernetes website repository](https://github.com/kubernetes/website),
  including [Deployment](https://github.com/kubernetes/website/blob/main/content/en/examples/application/deployment.yaml),
  [scaled Deployment](https://github.com/kubernetes/website/blob/main/content/en/examples/application/deployment-scale.yaml),
  [Service documentation](https://github.com/kubernetes/website/blob/main/content/en/docs/concepts/services-networking/service.md),
  and [ConfigMap example](https://github.com/kubernetes/website/blob/main/content/en/examples/configmap/configmap-multikeys.yaml).
  Kubernetes website documentation is licensed CC BY 4.0; attribution is to the
  Kubernetes Authors. These local files have formatting and comments adjusted for
  this benchmark corpus.
- `appveyor-benchmark.yml` is a reduced, adapted version of RapidYAML's
  [`bm/cases/appveyor.yml`](https://github.com/biojppm/rapidyaml/blob/master/bm/cases/appveyor.yml),
  which RapidYAML documents as a parser benchmark input. The source project is MIT
  licensed; copyright notice and permission notice are retained below. Changes were
  made to shorten and normalize the original configuration for this corpus.
- `benchmark-wide-mapping.yml` and `benchmark-nested-sequences.yml` are new synthetic
  stress fixtures in this repository, covering mapping width and nested collections.

### RapidYAML MIT notice

Copyright (c) 2018 Joao Paulo Magalhaes <dev@jpmag.me>

Permission is hereby granted, free of charge, to any person obtaining a copy of this
software and associated documentation files (the "Software"), to deal in the Software
without restriction, including without limitation the rights to use, copy, modify,
merge, publish, distribute, sublicense, and/or sell copies of the Software, and to
permit persons to whom the Software is furnished to do so, subject to the following
conditions:

The above copyright notice and this permission notice shall be included in all copies
or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED,
INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A
PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT
HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF
CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE
OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
