# Complete recorded measurements

Run `2026-12-03-short`. Elapsed time in µs/op; Error is the reported 99.9% interval half-width. Allocation units are shown explicitly. These are all exported measurements, including repetitions, not independent unique workloads.

## Typed objects


| Runtime | Operation | Workload | Implementation | Mean ± Error (µs/op) | Allocation/op |
| --- | --- | --- | --- | --- | --- |
| .NET 10 | Deserialize | Records | YamlLib | 21.2941 ± 6.99283 | 4,296 B |
| .NET 10 | Deserialize | Records | YamlDotNet | 320.4218 ± 55.00369 | 267,524 B |
| .NET 10 | Deserialize | Records | System.Text.Json | 11.5426 ± 8.08155 | 4,768 B |
| .NET 10 | Serialize | Records | YamlLib | 7.7013 ± 1.99376 | 6,264 B |
| .NET 10 | Serialize | Records | YamlDotNet | 253.7329 ± 49.89514 | 156,104 B |
| .NET 10 | Serialize | Records | System.Text.Json | 7.9293 ± 0.53773 | 5,664 B |
| .NET 10 | Deserialize | Small | YamlLib | 1.0203 ± 1.04573 | 304 B |
| .NET 10 | Deserialize | Small | YamlDotNet | 16.8572 ± 9.52517 | 21,522 B |
| .NET 10 | Deserialize | Small | System.Text.Json | 0.7006 ± 0.26565 | 776 B |
| .NET 10 | Serialize | Small | YamlLib | 0.4119 ± 0.04636 | 336 B |
| .NET 10 | Serialize | Small | YamlDotNet | 16.252 ± 0.75128 | 21,155 B |
| .NET 10 | Serialize | Small | System.Text.Json | 0.4839 ± 0.2406 | 608 B |
| .NET 10 | Deserialize | Text | YamlLib | 4.0796 ± 1.15072 | 6,528 B |
| .NET 10 | Deserialize | Text | YamlDotNet | 45.3411 ± 5.78854 | 36,108 B |
| .NET 10 | Deserialize | Text | System.Text.Json | 12.9034 ± 0.97089 | 7,000 B |
| .NET 10 | Serialize | Text | YamlLib | 5.108 ± 1.1214 | 8,480 B |
| .NET 10 | Serialize | Text | YamlDotNet | 77.0093 ± 9.73266 | 45,775 B |
| .NET 10 | Serialize | Text | System.Text.Json | 8.0784 ± 0.35787 | 12,272 B |
| .NET 11 | Deserialize | Records | YamlLib | 19.1366 ± 3.39284 | 4,296 B |
| .NET 11 | Deserialize | Records | YamlDotNet | 317.3335 ± 44.96238 | 262,284 B |
| .NET 11 | Deserialize | Records | System.Text.Json | 10.8619 ± 0.81391 | 4,768 B |
| .NET 11 | Serialize | Records | YamlLib | 8.2154 ± 1.78351 | 6,264 B |
| .NET 11 | Serialize | Records | YamlDotNet | 259.0582 ± 42.89384 | 155,944 B |
| .NET 11 | Serialize | Records | System.Text.Json | 7.3398 ± 0.28493 | 5,664 B |
| .NET 11 | Deserialize | Small | YamlLib | 0.9699 ± 0.11624 | 304 B |
| .NET 11 | Deserialize | Small | YamlDotNet | 16.5472 ± 1.28367 | 21,242 B |
| .NET 11 | Deserialize | Small | System.Text.Json | 0.6636 ± 0.14145 | 776 B |
| .NET 11 | Serialize | Small | YamlLib | 0.3887 ± 0.03109 | 336 B |
| .NET 11 | Serialize | Small | YamlDotNet | 16.757 ± 8.63808 | 20,995 B |
| .NET 11 | Serialize | Small | System.Text.Json | 0.4789 ± 0.11457 | 608 B |
| .NET 11 | Deserialize | Text | YamlLib | 3.9964 ± 1.51411 | 6,528 B |
| .NET 11 | Deserialize | Text | YamlDotNet | 43.0147 ± 12.3409 | 36,308 B |
| .NET 11 | Deserialize | Text | System.Text.Json | 12.6845 ± 4.18004 | 7,000 B |
| .NET 11 | Serialize | Text | YamlLib | 5.293 ± 2.08842 | 8,480 B |
| .NET 11 | Serialize | Text | YamlDotNet | 73.8836 ± 29.36535 | 45,695 B |
| .NET 11 | Serialize | Text | System.Text.Json | 5.4483 ± 0.97577 | 12,272 B |


## Large typed inputs · .NET 10


| Runtime | Operation | Workload | Implementation | Mean ± Error (µs/op) | Allocation/op |
| --- | --- | --- | --- | --- | --- |
| .NET 10 | Deserialize | 16 MiB target | YamlDotNet | 371,740 ± 186,257 | 227.61 MiB |
| .NET 10 | Deserialize | 16 MiB target | YamlLib | 47,800 ± 19,405 | 36.77 MiB |
| .NET 10 | Deserialize | 64 MiB target | YamlDotNet | 1,495,270 ± 433,244 | 884.72 MiB |
| .NET 10 | Deserialize | 64 MiB target | YamlLib | 187,720 ± 34,926 | 147.07 MiB |
| .NET 10 | Deserialize | 128 MiB target | YamlDotNet | 2,935,590 ± 728,706 | 1769.53 MiB |
| .NET 10 | Deserialize | 128 MiB target | YamlLib | 383,700 ± 559,778 | 294.14 MiB |
| .NET 10 | Serialize | 16 MiB target | YamlDotNet | 409,330 ± 84,845 | 141.33 MiB |
| .NET 10 | Serialize | 16 MiB target | YamlLib | 12,460 ± 632 | 36.73 MiB |
| .NET 10 | Serialize | 64 MiB target | YamlDotNet | 1,758,680 ± 302,230 | 566.44 MiB |
| .NET 10 | Serialize | 64 MiB target | YamlLib | 56,980 ± 18,625 | 147.11 MiB |
| .NET 10 | Serialize | 128 MiB target | YamlDotNet | 3,331,760 ± 213,456 | 1133.87 MiB |
| .NET 10 | Serialize | 128 MiB target | YamlLib | 111,770 ± 35,024 | 294.32 MiB |


## Real-world YAML · .NET 10


| Runtime | Operation | Workload | Implementation | Mean ± Error (µs/op) | Allocation/op |
| --- | --- | --- | --- | --- | --- |
| .NET 10 | Parse YAML | appveyor-benchmark | YamlDotNet | 39.2638 ± 7.00226 | 45,168 B |
| .NET 10 | Parse YAML | appveyor-benchmark | YamlLib | 4.1756 ± 1.549 | 5,152 B |
| .NET 10 | Parse YAML | azure(...)otnet [22] | YamlDotNet | 21.4402 ± 2.24427 | 32,064 B |
| .NET 10 | Parse YAML | azure(...)otnet [22] | YamlLib | 2.6217 ± 1.38175 | 3,504 B |
| .NET 10 | Parse YAML | azure(...)nimal [23] | YamlDotNet | 7.6602 ± 0.76094 | 15,280 B |
| .NET 10 | Parse YAML | azure(...)nimal [23] | YamlLib | 0.8262 ± 0.25899 | 1,136 B |
| .NET 10 | Parse YAML | azure(...)stage [26] | YamlDotNet | 33.8178 ± 6.88705 | 48,176 B |
| .NET 10 | Parse YAML | azure(...)stage [26] | YamlLib | 4.0263 ± 0.89867 | 5,464 B |
| .NET 10 | Parse YAML | bench(...)ences [26] | YamlDotNet | 32.3528 ± 8.50489 | 49,784 B |
| .NET 10 | Parse YAML | bench(...)ences [26] | YamlLib | 4.4703 ± 1.04506 | 4,752 B |
| .NET 10 | Parse YAML | bench(...)pping [22] | YamlDotNet | 33.0264 ± 18.76495 | 41,616 B |
| .NET 10 | Parse YAML | bench(...)pping [22] | YamlLib | 4.1985 ± 0.70304 | 5,224 B |
| .NET 10 | Parse YAML | k8s-configmap | YamlDotNet | 8.1991 ± 2.54226 | 15,976 B |
| .NET 10 | Parse YAML | k8s-configmap | YamlLib | 0.8815 ± 0.03898 | 1,208 B |
| .NET 10 | Parse YAML | k8s-deployment | YamlDotNet | 17.6577 ± 5.07432 | 29,800 B |
| .NET 10 | Parse YAML | k8s-deployment | YamlLib | 2.0755 ± 0.20424 | 2,688 B |
| .NET 10 | Parse YAML | k8s-deployment-scale | YamlDotNet | 17.0932 ± 3.04127 | 29,800 B |
| .NET 10 | Parse YAML | k8s-deployment-scale | YamlLib | 2.0752 ± 0.47541 | 2,688 B |
| .NET 10 | Parse YAML | k8s-service | YamlDotNet | 10.4008 ± 0.8127 | 19,896 B |
| .NET 10 | Parse YAML | k8s-service | YamlLib | 1.2279 ± 0.93562 | 1,696 B |
| .NET 10 | Emit YAML | appveyor-benchmark | YamlDotNet | 19.9136 ± 4.06681 | 16,616 B |
| .NET 10 | Emit YAML | appveyor-benchmark | YamlLib | 1.0935 ± 0.50169 | 2,256 B |
| .NET 10 | Emit YAML | azure(...)otnet [22] | YamlDotNet | 12.092 ± 7.1447 | 10,464 B |
| .NET 10 | Emit YAML | azure(...)otnet [22] | YamlLib | 0.9049 ± 2.25672 | 1,152 B |
| .NET 10 | Emit YAML | azure(...)nimal [23] | YamlDotNet | 3.5046 ± 0.74938 | 4,368 B |
| .NET 10 | Emit YAML | azure(...)nimal [23] | YamlLib | 0.1997 ± 0.04497 | 296 B |
| .NET 10 | Emit YAML | azure(...)stage [26] | YamlDotNet | 15.4367 ± 1.6058 | 14,712 B |
| .NET 10 | Emit YAML | azure(...)stage [26] | YamlLib | 1.0843 ± 0.15821 | 1,872 B |
| .NET 10 | Emit YAML | bench(...)ences [26] | YamlDotNet | 12.6257 ± 1.3252 | 15,008 B |
| .NET 10 | Emit YAML | bench(...)ences [26] | YamlLib | 1.0937 ± 0.13424 | 1,664 B |
| .NET 10 | Emit YAML | bench(...)pping [22] | YamlDotNet | 15.2604 ± 9.17699 | 12,872 B |
| .NET 10 | Emit YAML | bench(...)pping [22] | YamlLib | 0.8153 ± 0.06641 | 1,600 B |
| .NET 10 | Emit YAML | k8s-configmap | YamlDotNet | 3.4134 ± 1.19655 | 4,456 B |
| .NET 10 | Emit YAML | k8s-configmap | YamlLib | 0.2634 ± 0.06015 | 296 B |
| .NET 10 | Emit YAML | k8s-deployment | YamlDotNet | 7.0812 ± 3.40143 | 8,576 B |
| .NET 10 | Emit YAML | k8s-deployment | YamlLib | 0.5766 ± 0.32527 | 680 B |
| .NET 10 | Emit YAML | k8s-deployment-scale | YamlDotNet | 7.513 ± 5.21325 | 8,576 B |
| .NET 10 | Emit YAML | k8s-deployment-scale | YamlLib | 0.5786 ± 0.32919 | 680 B |
| .NET 10 | Emit YAML | k8s-service | YamlDotNet | 4.4153 ± 1.00729 | 5,488 B |
| .NET 10 | Emit YAML | k8s-service | YamlLib | 0.3234 ± 0.07783 | 376 B |


## Parser and emitter · both runtimes


| Runtime | Operation | Workload | Implementation | Mean ± Error (µs/op) | Allocation/op |
| --- | --- | --- | --- | --- | --- |
| .NET 10 | Parse YAML | AppSettings / Large | YamlDotNet | 190.0951 ± 19.22531 | 252,368 B |
| .NET 10 | Parse YAML | AppSettings / Large | YamlLib | 27.3344 ± 2.31715 | 23,224 B |
| .NET 10 | Parse YAML | AppSettings / Medium | YamlDotNet | 58.2309 ± 4.17265 | 77,872 B |
| .NET 10 | Parse YAML | AppSettings / Medium | YamlLib | 7.2398 ± 0.75231 | 8,184 B |
| .NET 10 | Parse YAML | AppSettings / Small | YamlDotNet | 25.902 ± 3.17044 | 38,552 B |
| .NET 10 | Parse YAML | AppSettings / Small | YamlLib | 3.0117 ± 0.20587 | 4,568 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Large | YamlDotNet | 8,448.1375 ± 657.93797 | 8,408,856 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Large | YamlLib | 879.1182 ± 191.97576 | 761,008 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Medium | YamlDotNet | 1,405.1969 ± 2.40734 | 1,695,080 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Medium | YamlLib | 171.1945 ± 20.53159 | 157,048 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Small | YamlDotNet | 164.7652 ± 8.57926 | 184,424 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Small | YamlLib | 18.1172 ± 1.90896 | 19,056 B |
| .NET 10 | Parse YAML | Minimal / Large | YamlDotNet | 88.3276 ± 2.49251 | 135,264 B |
| .NET 10 | Parse YAML | Minimal / Large | YamlLib | 12.785 ± 1.20478 | 12,752 B |
| .NET 10 | Parse YAML | Minimal / Medium | YamlDotNet | 21.1573 ± 4.54717 | 36,528 B |
| .NET 10 | Parse YAML | Minimal / Medium | YamlLib | 2.9482 ± 0.10453 | 3,152 B |
| .NET 10 | Parse YAML | Minimal / Small | YamlDotNet | 6.002 ± 0.61415 | 14,256 B |
| .NET 10 | Parse YAML | Minimal / Small | YamlLib | 0.7204 ± 0.01618 | 960 B |
| .NET 10 | Parse YAML | Services / Large | YamlDotNet | 255.0771 ± 42.10575 | 334,744 B |
| .NET 10 | Parse YAML | Services / Large | YamlLib | 35.707 ± 2.59137 | 34,544 B |
| .NET 10 | Parse YAML | Services / Medium | YamlDotNet | 60.7126 ± 5.05498 | 83,688 B |
| .NET 10 | Parse YAML | Services / Medium | YamlLib | 8.3886 ± 0.3618 | 8,624 B |
| .NET 10 | Parse YAML | Services / Small | YamlDotNet | 16.5465 ± 2.18243 | 27,144 B |
| .NET 10 | Parse YAML | Services / Small | YamlLib | 2.1706 ± 0.21409 | 2,752 B |
| .NET 10 | Parse YAML | TypedValues / Large | YamlDotNet | 245.5458 ± 16.62591 | 331,784 B |
| .NET 10 | Parse YAML | TypedValues / Large | YamlLib | 36.5946 ± 3.99181 | 34,272 B |
| .NET 10 | Parse YAML | TypedValues / Medium | YamlDotNet | 58.8843 ± 8.07588 | 83,288 B |
| .NET 10 | Parse YAML | TypedValues / Medium | YamlLib | 8.7796 ± 0.79228 | 8,584 B |
| .NET 10 | Parse YAML | TypedValues / Small | YamlDotNet | 16.2561 ± 0.65782 | 27,424 B |
| .NET 10 | Parse YAML | TypedValues / Small | YamlLib | 2.4149 ± 0.3958 | 2,872 B |
| .NET 10 | Emit YAML | AppSettings / Large | YamlDotNet | 88.365 ± 20.15141 | 79,104 B |
| .NET 10 | Emit YAML | AppSettings / Large | YamlLib | 6.3148 ± 0.7368 | 9,256 B |
| .NET 10 | Emit YAML | AppSettings / Medium | YamlDotNet | 26.8652 ± 1.07504 | 23,800 B |
| .NET 10 | Emit YAML | AppSettings / Medium | YamlLib | 1.958 ± 0.51577 | 2,856 B |
| .NET 10 | Emit YAML | AppSettings / Small | YamlDotNet | 13.6072 ± 1.02023 | 12,024 B |
| .NET 10 | Emit YAML | AppSettings / Small | YamlLib | 0.826 ± 0.07097 | 1,416 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Large | YamlDotNet | 3,649.3581 ± 837.99478 | 2,675,414 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Large | YamlLib | 272.3574 ± 10.2883 | 489,185 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Medium | YamlDotNet | 681.8742 ± 287.99937 | 548,824 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Medium | YamlLib | 88.8003 ± 42.9724 | 98,247 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Small | YamlDotNet | 71.3267 ± 4.49143 | 65,960 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Small | YamlLib | 5.1421 ± 0.64012 | 10,280 B |
| .NET 10 | Emit YAML | Minimal / Large | YamlDotNet | 37.7459 ± 3.27566 | 37,392 B |
| .NET 10 | Emit YAML | Minimal / Large | YamlLib | 3.0969 ± 0.25161 | 3,664 B |
| .NET 10 | Emit YAML | Minimal / Medium | YamlDotNet | 8.8705 ± 1.15194 | 10,056 B |
| .NET 10 | Emit YAML | Minimal / Medium | YamlLib | 0.7341 ± 0.0922 | 824 B |
| .NET 10 | Emit YAML | Minimal / Small | YamlDotNet | 2.5414 ± 0.2319 | 3,736 B |
| .NET 10 | Emit YAML | Minimal / Small | YamlLib | 0.1837 ± 0.00933 | 200 B |
| .NET 10 | Emit YAML | Services / Large | YamlDotNet | 123.4409 ± 2.62953 | 102,960 B |
| .NET 10 | Emit YAML | Services / Large | YamlLib | 9.3062 ± 1.33811 | 14,384 B |
| .NET 10 | Emit YAML | Services / Medium | YamlDotNet | 28.437 ± 3.84696 | 25,928 B |
| .NET 10 | Emit YAML | Services / Medium | YamlLib | 2.1472 ± 0.17676 | 3,304 B |
| .NET 10 | Emit YAML | Services / Small | YamlDotNet | 7.9526 ± 1.70745 | 8,168 B |
| .NET 10 | Emit YAML | Services / Small | YamlLib | 0.5285 ± 0.04357 | 808 B |
| .NET 10 | Emit YAML | TypedValues / Large | YamlDotNet | 123.5397 ± 55.53167 | 101,320 B |
| .NET 10 | Emit YAML | TypedValues / Large | YamlLib | 9.7353 ± 3.00899 | 12,608 B |
| .NET 10 | Emit YAML | TypedValues / Medium | YamlDotNet | 28.5814 ± 16.7608 | 25,792 B |
| .NET 10 | Emit YAML | TypedValues / Medium | YamlLib | 2.5392 ± 6.21988 | 2,936 B |
| .NET 10 | Emit YAML | TypedValues / Small | YamlDotNet | 8.6566 ± 2.88934 | 8,432 B |
| .NET 10 | Emit YAML | TypedValues / Small | YamlLib | 0.6819 ± 0.26825 | 808 B |
| .NET 11 | Parse YAML | AppSettings / Large | YamlDotNet | 196.4583 ± 27.3164 | 252,368 B |
| .NET 11 | Parse YAML | AppSettings / Large | YamlLib | 26.0259 ± 3.96451 | 23,224 B |
| .NET 11 | Parse YAML | AppSettings / Medium | YamlDotNet | 57.7107 ± 9.21281 | 77,872 B |
| .NET 11 | Parse YAML | AppSettings / Medium | YamlLib | 7.0633 ± 1.07608 | 8,184 B |
| .NET 11 | Parse YAML | AppSettings / Small | YamlDotNet | 25.8513 ± 9.88002 | 38,552 B |
| .NET 11 | Parse YAML | AppSettings / Small | YamlLib | 2.9885 ± 0.00565 | 4,568 B |
| .NET 11 | Parse YAML | ISA95-B2MML / Large | YamlDotNet | 8,214.1995 ± 1,413.3886 | 8,408,856 B |
| .NET 11 | Parse YAML | ISA95-B2MML / Large | YamlLib | 885.8379 ± 47.02823 | 761,008 B |
| .NET 11 | Parse YAML | ISA95-B2MML / Medium | YamlDotNet | 1,372.1319 ± 361.13397 | 1,695,080 B |
| .NET 11 | Parse YAML | ISA95-B2MML / Medium | YamlLib | 183.5097 ± 184.11266 | 157,048 B |
| .NET 11 | Parse YAML | ISA95-B2MML / Small | YamlDotNet | 144.2464 ± 49.56184 | 184,424 B |
| .NET 11 | Parse YAML | ISA95-B2MML / Small | YamlLib | 18.3373 ± 0.78628 | 19,056 B |
| .NET 11 | Parse YAML | Minimal / Large | YamlDotNet | 90.6234 ± 14.22028 | 135,264 B |
| .NET 11 | Parse YAML | Minimal / Large | YamlLib | 12.2462 ± 5.51994 | 12,752 B |
| .NET 11 | Parse YAML | Minimal / Medium | YamlDotNet | 21.2856 ± 7.61875 | 36,528 B |
| .NET 11 | Parse YAML | Minimal / Medium | YamlLib | 2.9008 ± 0.26667 | 3,152 B |
| .NET 11 | Parse YAML | Minimal / Small | YamlDotNet | 5.9965 ± 0.70667 | 14,256 B |
| .NET 11 | Parse YAML | Minimal / Small | YamlLib | 0.7406 ± 0.37162 | 960 B |
| .NET 11 | Parse YAML | Services / Large | YamlDotNet | 272.9611 ± 54.97217 | 334,744 B |
| .NET 11 | Parse YAML | Services / Large | YamlLib | 41.7864 ± 7.8238 | 34,544 B |
| .NET 11 | Parse YAML | Services / Medium | YamlDotNet | 69.0868 ± 11.69496 | 83,688 B |
| .NET 11 | Parse YAML | Services / Medium | YamlLib | 9.082 ± 5.27333 | 8,624 B |
| .NET 11 | Parse YAML | Services / Small | YamlDotNet | 17.7035 ± 7.43476 | 27,144 B |
| .NET 11 | Parse YAML | Services / Small | YamlLib | 2.2075 ± 0.2098 | 2,752 B |
| .NET 11 | Parse YAML | TypedValues / Large | YamlDotNet | 275.8295 ± 875.35589 | 331,784 B |
| .NET 11 | Parse YAML | TypedValues / Large | YamlLib | 41.3869 ± 13.00073 | 34,272 B |
| .NET 11 | Parse YAML | TypedValues / Medium | YamlDotNet | 59.7568 ± 37.78779 | 83,288 B |
| .NET 11 | Parse YAML | TypedValues / Medium | YamlLib | 9.5428 ± 1.08419 | 8,584 B |
| .NET 11 | Parse YAML | TypedValues / Small | YamlDotNet | 17.0879 ± 9.27968 | 27,424 B |
| .NET 11 | Parse YAML | TypedValues / Small | YamlLib | 2.514 ± 0.24813 | 2,872 B |
| .NET 11 | Emit YAML | AppSettings / Large | YamlDotNet | 90.5871 ± 7.03679 | 79,072 B |
| .NET 11 | Emit YAML | AppSettings / Large | YamlLib | 6.4082 ± 2.5591 | 9,256 B |
| .NET 11 | Emit YAML | AppSettings / Medium | YamlDotNet | 28.5853 ± 7.4203 | 23,768 B |
| .NET 11 | Emit YAML | AppSettings / Medium | YamlLib | 1.9975 ± 0.33381 | 2,856 B |
| .NET 11 | Emit YAML | AppSettings / Small | YamlDotNet | 14.7341 ± 0.0493 | 11,992 B |
| .NET 11 | Emit YAML | AppSettings / Small | YamlLib | 0.9077 ± 0.25165 | 1,416 B |
| .NET 11 | Emit YAML | ISA95-B2MML / Large | YamlDotNet | 3,924.3133 ± 294.24591 | 2,675,386 B |
| .NET 11 | Emit YAML | ISA95-B2MML / Large | YamlLib | 313.1225 ± 50.85844 | 489,188 B |
| .NET 11 | Emit YAML | ISA95-B2MML / Medium | YamlDotNet | 766.6188 ± 488.89809 | 548,792 B |
| .NET 11 | Emit YAML | ISA95-B2MML / Medium | YamlLib | 90.718 ± 26.27486 | 98,247 B |
| .NET 11 | Emit YAML | ISA95-B2MML / Small | YamlDotNet | 78.6557 ± 48.71452 | 65,928 B |
| .NET 11 | Emit YAML | ISA95-B2MML / Small | YamlLib | 5.1181 ± 1.23913 | 10,280 B |
| .NET 11 | Emit YAML | Minimal / Large | YamlDotNet | 41.2554 ± 4.94445 | 37,360 B |
| .NET 11 | Emit YAML | Minimal / Large | YamlLib | 3.2493 ± 0.18929 | 3,664 B |
| .NET 11 | Emit YAML | Minimal / Medium | YamlDotNet | 9.5686 ± 0.40408 | 10,024 B |
| .NET 11 | Emit YAML | Minimal / Medium | YamlLib | 0.8045 ± 0.64932 | 824 B |
| .NET 11 | Emit YAML | Minimal / Small | YamlDotNet | 2.7525 ± 0.48349 | 3,704 B |
| .NET 11 | Emit YAML | Minimal / Small | YamlLib | 0.1946 ± 0.09925 | 200 B |
| .NET 11 | Emit YAML | Services / Large | YamlDotNet | 135.4915 ± 91.37931 | 102,928 B |
| .NET 11 | Emit YAML | Services / Large | YamlLib | 8.4233 ± 2.05084 | 14,384 B |
| .NET 11 | Emit YAML | Services / Medium | YamlDotNet | 31.4236 ± 4.25851 | 25,896 B |
| .NET 11 | Emit YAML | Services / Medium | YamlLib | 2.0098 ± 0.44098 | 3,304 B |
| .NET 11 | Emit YAML | Services / Small | YamlDotNet | 8.2668 ± 1.39177 | 8,136 B |
| .NET 11 | Emit YAML | Services / Small | YamlLib | 0.5169 ± 0.38852 | 808 B |
| .NET 11 | Emit YAML | TypedValues / Large | YamlDotNet | 118.6148 ± 38.63208 | 101,288 B |
| .NET 11 | Emit YAML | TypedValues / Large | YamlLib | 9.4784 ± 2.24216 | 12,608 B |
| .NET 11 | Emit YAML | TypedValues / Medium | YamlDotNet | 30.1383 ± 9.06388 | 25,760 B |
| .NET 11 | Emit YAML | TypedValues / Medium | YamlLib | 2.3608 ± 1.02521 | 2,936 B |
| .NET 11 | Emit YAML | TypedValues / Small | YamlDotNet | 8.7735 ± 2.20885 | 8,400 B |
| .NET 11 | Emit YAML | TypedValues / Small | YamlLib | 0.6353 ± 0.12897 | 808 B |


## Runtime snapshot · AppSettings


| Runtime | Operation | Workload | Implementation | Mean ± Error (µs/op) | Allocation/op |
| --- | --- | --- | --- | --- | --- |
| .NET 10 | Parse YAML | AppSettings / Large | YamlDotNet | 192.248 ± 46.3854 | 246.45 KiB |
| .NET 10 | Parse YAML | AppSettings / Large | YamlLib | 25.968 ± 12.7005 | 22.68 KiB |
| .NET 10 | Emit YAML | AppSettings / Large | YamlDotNet | 86.226 ± 12.6569 | 77.25 KiB |
| .NET 10 | Emit YAML | AppSettings / Large | YamlLib | 6.441 ± 0.793 | 9.04 KiB |
| .NET 11 | Parse YAML | AppSettings / Large | YamlDotNet | 194.779 ± 26.119 | 246.45 KiB |
| .NET 11 | Parse YAML | AppSettings / Large | YamlLib | 26.5 ± 13.297 | 22.68 KiB |
| .NET 11 | Emit YAML | AppSettings / Large | YamlDotNet | 95.066 ± 32.109 | 77.22 KiB |
| .NET 11 | Emit YAML | AppSettings / Large | YamlLib | 6.341 ± 1.559 | 9.04 KiB |


## Previous package vs current


| Runtime | Operation | Workload | Implementation | Mean ± Error (µs/op) | Allocation/op |
| --- | --- | --- | --- | --- | --- |
| .NET 10 | Deserialize | Records | Previous package | 25.1167 ± 5.54091 | 8,616 B |
| .NET 10 | Deserialize | Records | YamlLib | 20.8978 ± 1.93538 | 4,296 B |
| .NET 10 | Deserialize | Small | Previous package | 1.1758 ± 0.16902 | 656 B |
| .NET 10 | Deserialize | Small | YamlLib | 1.0058 ± 0.0919 | 304 B |
| .NET 10 | Deserialize | Text | Previous package | 3.8259 ± 0.52642 | 6,880 B |
| .NET 10 | Deserialize | Text | YamlLib | 3.9288 ± 1.02554 | 6,528 B |
| .NET 10 | Serialize | Records | Previous package | 9.8197 ± 0.23355 | 10,856 B |
| .NET 10 | Serialize | Records | YamlLib | 8.1385 ± 1.26547 | 6,264 B |
| .NET 10 | Serialize | Small | Previous package | 0.5226 ± 0.04249 | 816 B |
| .NET 10 | Serialize | Small | YamlLib | 0.4113 ± 0.15805 | 336 B |
| .NET 10 | Serialize | Text | Previous package | 5.2882 ± 0.61803 | 9,104 B |
| .NET 10 | Serialize | Text | YamlLib | 5.1566 ± 0.7194 | 8,480 B |
| .NET 11 | Deserialize | Records | Previous package | 22.8563 ± 7.12176 | 8,616 B |
| .NET 11 | Deserialize | Records | YamlLib | 19.8334 ± 17.49238 | 4,296 B |
| .NET 11 | Deserialize | Small | Previous package | 1.2201 ± 0.30826 | 656 B |
| .NET 11 | Deserialize | Small | YamlLib | 0.9866 ± 0.23833 | 304 B |
| .NET 11 | Deserialize | Text | Previous package | 4.0423 ± 0.68373 | 6,880 B |
| .NET 11 | Deserialize | Text | YamlLib | 4.1065 ± 1.82616 | 6,528 B |
| .NET 11 | Serialize | Records | Previous package | 10.2729 ± 2.6979 | 10,856 B |
| .NET 11 | Serialize | Records | YamlLib | 7.8736 ± 0.52185 | 6,264 B |
| .NET 11 | Serialize | Small | Previous package | 0.5374 ± 0.007 | 816 B |
| .NET 11 | Serialize | Small | YamlLib | 0.4078 ± 0.21383 | 336 B |
| .NET 11 | Serialize | Text | Previous package | 5.4458 ± 1.84813 | 9,104 B |
| .NET 11 | Serialize | Text | YamlLib | 5.2496 ± 0.78263 | 8,480 B |


## First serialization · matched


| Runtime | Operation | Workload | Implementation | Mean ± Error (µs/op) | Allocation/op |
| --- | --- | --- | --- | --- | --- |
| .NET 10 | First serialize | Fresh serializer | Previous package | 2,824 ± 384.5 | 126.25 KiB |
| .NET 10 | First serialize | Fresh serializer | YamlLib | 3,095 ± 3,632 | 77.33 KiB |
| .NET 11 | First serialize | Fresh serializer | Previous package | 2,724 ± 3,277.9 | 126.25 KiB |
| .NET 11 | First serialize | Fresh serializer | YamlLib | 2,935 ± 648.6 | 76.87 KiB |


## First serialization · standalone


| Runtime | Operation | Workload | Implementation | Mean ± Error (µs/op) | Allocation/op |
| --- | --- | --- | --- | --- | --- |
| .NET 10 | First serialize | Fresh serializer | YamlLib | 3,087 ± 963 | 77.34 KiB |
| .NET 11 | First serialize | Fresh serializer | YamlLib | 2,955 ± 831.2 | 76.83 KiB |


## Earlier corpus run · .NET 10


| Runtime | Operation | Workload | Implementation | Mean ± Error (µs/op) | Allocation/op |
| --- | --- | --- | --- | --- | --- |
| .NET 10 | Parse YAML | AppSettings / Large | YamlDotNet | 201.2982 ± 243.65978 | 252,368 B |
| .NET 10 | Parse YAML | AppSettings / Large | YamlLib | 27.1712 ± 3.02374 | 23,224 B |
| .NET 10 | Parse YAML | AppSettings / Medium | YamlDotNet | 58.2143 ± 32.43765 | 77,872 B |
| .NET 10 | Parse YAML | AppSettings / Medium | YamlLib | 9.0419 ± 21.64004 | 8,184 B |
| .NET 10 | Parse YAML | AppSettings / Small | YamlDotNet | 29.0132 ± 15.59209 | 38,552 B |
| .NET 10 | Parse YAML | AppSettings / Small | YamlLib | 3.1485 ± 1.85363 | 4,568 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Large | YamlDotNet | 8,387.9339 ± 1,273.14099 | 8,408,856 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Large | YamlLib | 892.1822 ± 66.96296 | 761,008 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Medium | YamlDotNet | 1,486.8607 ± 849.80585 | 1,695,080 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Medium | YamlLib | 178.0781 ± 42.71479 | 157,048 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Small | YamlDotNet | 151.2678 ± 18.49525 | 184,424 B |
| .NET 10 | Parse YAML | ISA95-B2MML / Small | YamlLib | 18.8178 ± 1.30324 | 19,056 B |
| .NET 10 | Parse YAML | Minimal / Large | YamlDotNet | 93.306 ± 14.09226 | 135,264 B |
| .NET 10 | Parse YAML | Minimal / Large | YamlLib | 13.1841 ± 0.91622 | 12,752 B |
| .NET 10 | Parse YAML | Minimal / Medium | YamlDotNet | 21.9136 ± 3.14028 | 36,528 B |
| .NET 10 | Parse YAML | Minimal / Medium | YamlLib | 3.1383 ± 1.49287 | 3,152 B |
| .NET 10 | Parse YAML | Minimal / Small | YamlDotNet | 6.028 ± 0.84778 | 14,256 B |
| .NET 10 | Parse YAML | Minimal / Small | YamlLib | 0.702 ± 0.07143 | 960 B |
| .NET 10 | Parse YAML | Services / Large | YamlDotNet | 266.0305 ± 59.18019 | 334,744 B |
| .NET 10 | Parse YAML | Services / Large | YamlLib | 36.3395 ± 0.84341 | 34,544 B |
| .NET 10 | Parse YAML | Services / Medium | YamlDotNet | 60.9115 ± 6.65294 | 83,688 B |
| .NET 10 | Parse YAML | Services / Medium | YamlLib | 8.8244 ± 3.57503 | 8,624 B |
| .NET 10 | Parse YAML | Services / Small | YamlDotNet | 17.1911 ± 2.32965 | 27,144 B |
| .NET 10 | Parse YAML | Services / Small | YamlLib | 2.2619 ± 0.66187 | 2,752 B |
| .NET 10 | Parse YAML | TypedValues / Large | YamlDotNet | 245.9236 ± 58.17946 | 331,784 B |
| .NET 10 | Parse YAML | TypedValues / Large | YamlLib | 37.5004 ± 5.51726 | 34,272 B |
| .NET 10 | Parse YAML | TypedValues / Medium | YamlDotNet | 60.7749 ± 31.85814 | 83,288 B |
| .NET 10 | Parse YAML | TypedValues / Medium | YamlLib | 9.2937 ± 0.48961 | 8,584 B |
| .NET 10 | Parse YAML | TypedValues / Small | YamlDotNet | 16.6726 ± 1.41583 | 27,424 B |
| .NET 10 | Parse YAML | TypedValues / Small | YamlLib | 2.4751 ± 0.27959 | 2,872 B |
| .NET 10 | Emit YAML | AppSettings / Large | YamlDotNet | 89.0967 ± 17.66534 | 79,104 B |
| .NET 10 | Emit YAML | AppSettings / Large | YamlLib | 6.5916 ± 1.91989 | 9,256 B |
| .NET 10 | Emit YAML | AppSettings / Medium | YamlDotNet | 28.259 ± 4.02442 | 23,800 B |
| .NET 10 | Emit YAML | AppSettings / Medium | YamlLib | 2.0688 ± 1.13213 | 2,856 B |
| .NET 10 | Emit YAML | AppSettings / Small | YamlDotNet | 13.7409 ± 1.56437 | 12,024 B |
| .NET 10 | Emit YAML | AppSettings / Small | YamlLib | 0.8429 ± 0.04533 | 1,416 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Large | YamlDotNet | 3,484.0688 ± 713.44253 | 2,675,432 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Large | YamlLib | 271.709 ± 30.63654 | 489,166 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Medium | YamlDotNet | 674.1228 ± 102.19776 | 548,824 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Medium | YamlLib | 78.5505 ± 22.57321 | 98,239 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Small | YamlDotNet | 71.5479 ± 6.94152 | 65,960 B |
| .NET 10 | Emit YAML | ISA95-B2MML / Small | YamlLib | 5.1169 ± 1.29931 | 10,280 B |
| .NET 10 | Emit YAML | Minimal / Large | YamlDotNet | 37.2347 ± 9.48613 | 37,392 B |
| .NET 10 | Emit YAML | Minimal / Large | YamlLib | 2.9975 ± 0.00683 | 3,664 B |
| .NET 10 | Emit YAML | Minimal / Medium | YamlDotNet | 9.006 ± 4.58112 | 10,056 B |
| .NET 10 | Emit YAML | Minimal / Medium | YamlLib | 0.7255 ± 0.04969 | 824 B |
| .NET 10 | Emit YAML | Minimal / Small | YamlDotNet | 2.4829 ± 0.21041 | 3,736 B |
| .NET 10 | Emit YAML | Minimal / Small | YamlLib | 0.1892 ± 0.03723 | 200 B |
| .NET 10 | Emit YAML | Services / Large | YamlDotNet | 120.7868 ± 4.84205 | 102,960 B |
| .NET 10 | Emit YAML | Services / Large | YamlLib | 8.8823 ± 1.42 | 14,384 B |
| .NET 10 | Emit YAML | Services / Medium | YamlDotNet | 29.3032 ± 0.81669 | 25,928 B |
| .NET 10 | Emit YAML | Services / Medium | YamlLib | 2.0129 ± 0.17403 | 3,304 B |
| .NET 10 | Emit YAML | Services / Small | YamlDotNet | 7.809 ± 0.68332 | 8,168 B |
| .NET 10 | Emit YAML | Services / Small | YamlLib | 0.5009 ± 0.05435 | 808 B |
| .NET 10 | Emit YAML | TypedValues / Large | YamlDotNet | 113.1633 ± 10.76967 | 101,320 B |
| .NET 10 | Emit YAML | TypedValues / Large | YamlLib | 8.8502 ± 0.26224 | 12,608 B |
| .NET 10 | Emit YAML | TypedValues / Medium | YamlDotNet | 26.8723 ± 3.64304 | 25,792 B |
| .NET 10 | Emit YAML | TypedValues / Medium | YamlLib | 2.1367 ± 0.06653 | 2,936 B |
| .NET 10 | Emit YAML | TypedValues / Small | YamlDotNet | 7.9434 ± 0.81145 | 8,432 B |
| .NET 10 | Emit YAML | TypedValues / Small | YamlLib | 0.6323 ± 0.18968 | 808 B |
