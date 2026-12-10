```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26200.9106/25H2/2025Update/HudsonValley2)
12th Gen Intel Core i7-1255U 1.70GHz, 1 CPU, 12 logical and 10 physical cores
.NET SDK 10.0.302
  [Host]     : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3


```
| Method | Mean     | Error    | StdDev   | Median   | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------- |---------:|---------:|---------:|---------:|------:|--------:|-------:|----------:|------------:|
| EfCore | 877.6 μs | 31.53 μs | 89.46 μs | 850.9 μs |  1.01 |    0.14 | 9.7656 |  60.86 KB |        1.00 |
| Dapper | 666.9 μs | 22.34 μs | 62.65 μs | 655.7 μs |  0.77 |    0.10 |      - |   3.04 KB |        0.05 |
