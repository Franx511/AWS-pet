```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26200.9106/25H2/2025Update/HudsonValley2)
12th Gen Intel Core i7-1255U 1.70GHz, 1 CPU, 12 logical and 10 physical cores
.NET SDK 10.0.302
  [Host]     : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3


```
| Method         | Mean       | Error     | StdDev     | Median     | Ratio | RatioSD | Gen0     | Gen1    | Allocated  | Alloc Ratio |
|--------------- |-----------:|----------:|-----------:|-----------:|------:|--------:|---------:|--------:|-----------:|------------:|
| Naive          | 151.911 ms | 9.7936 ms | 28.5683 ms | 144.019 ms | 1.031 |    0.26 | 333.3333 |       - | 2198.25 KB |        1.00 |
| WithInclude    |   3.177 ms | 0.1175 ms |  0.3237 ms |   3.061 ms | 0.022 |    0.00 |  93.7500 | 23.4375 |  593.78 KB |        0.27 |
| WithProjection |   1.452 ms | 0.0681 ms |  0.1944 ms |   1.367 ms | 0.010 |    0.00 |   7.8125 |       - |   57.98 KB |        0.03 |
