# DataLens

[![NuGet](https://img.shields.io/nuget/v/DataLens.svg)](https://www.nuget.org/packages/DataLens)
[![NuGet Downloads](https://img.shields.io/nuget/dt/DataLens.svg)](https://www.nuget.org/packages/DataLens)
[![Build](https://github.com/iyulab/DataLens/actions/workflows/publish.yml/badge.svg)](https://github.com/iyulab/DataLens/actions/workflows/publish.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

A .NET library for exploratory data analysis and statistical profiling.

## Overview

DataLens answers the question: **"What's in my data?"** — before you clean it, before you model it.

Given a CSV/JSON/Excel dataset, DataLens produces comprehensive statistical analysis that helps you understand distributions, relationships, patterns, and anomalies. It combines [FilePrepper](https://github.com/iyulab/FilePrepper) for data ingestion with [UInsight](https://github.com/iyulab/u-insight) (Rust FFI) for high-performance computation.

## Where DataLens Fits

```
CSV / JSON
  │
  ├── "Understand" → DataLens    → Analysis result + JSON
  │
  ├── "Clean"      → FilePrepper → Cleaned CSV
  │
  └── "Predict"    → MLoop       → Models, predictions
```

| Tool | Purpose | Input | Output |
|------|---------|-------|--------|
| **DataLens** | Understand your data | CSV / JSON / Excel | Analysis result objects, JSON |
| **FilePrepper** | Clean & transform data | CSV | Cleaned CSV |
| **MLoop** | Train & deploy ML models | CSV | ML model, predictions |

DataLens is not a replacement for FilePrepper or MLoop — it's the **first step** before either of them.

## Quick Start

### Installation

```bash
dotnet add package DataLens
```

### One-Line Analysis

```csharp
using DataLens;

// Run the full analysis pipeline and write the result as JSON
var analysis = await DataLensEngine.Analyze("manufacturing_data.csv");
await analysis.ToJsonAsync("results.json");
```

> HTML / chart rendering is intentionally out of scope. Pair the `AnalysisResult`
> with a renderer of your choice (Plotly.NET, ScottPlot, OxyPlot) or a future
> companion package such as `DataLens.Reports.Plotly`.

### POCO Collections (no file required)

```csharp
using DataLens;

record Sale(DateTime 주문일자, decimal 금액, string 고객명);

var sales = new List<Sale>
{
    new(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), 1000m, "갑"),
    new(new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc), 2500m, "을"),
    // ...
};

var analysis = await DataLensEngine.Analyze(sales);
```

`IEnumerable<T>` is a first-class input. POCO properties are extracted via
reflection (`[JsonIgnore]` and `[DataLensIgnore]` are honored). Dictionary-like
inputs (`IDictionary<string, object?>`, `ExpandoObject`) are also supported —
keys become column names. Custom selectors and header aliases are available
via `EnumerableSourceOptions<T>`.

### Programmatic Access

```csharp
using DataLens;

var analysis = await DataLensEngine.Analyze("manufacturing_data.csv");

// Profile (row/column counts, per-column null %, type, basic stats)
Console.WriteLine($"Rows: {analysis.Profile!.RowCount}, Cols: {analysis.Profile.ColumnCount}");
foreach (var col in analysis.Profile.Columns)
{
    Console.WriteLine($"{col.Name}: type={col.DataType}, null={col.NullPercentage:F1}%");
}

// Descriptive statistics (mean, std, skew, kurtosis, ...)
foreach (var col in analysis.Descriptive!.Columns)
{
    Console.WriteLine($"{col.Name}: mean={col.Mean:F3}, skew={col.Skewness:F3}");
}

// Correlation — high pairs already filtered by AnalysisOptions.CorrelationThreshold
foreach (var pair in analysis.Correlation!.HighCorrelationPairs)
{
    Console.WriteLine($"{pair.Column1} ~ {pair.Column2}: r={pair.Value:F3}");
}

// Clusters
var kmeans = analysis.Clusters!.KMeans;
if (kmeans is not null)
{
    Console.WriteLine($"K={kmeans.K}, WCSS={kmeans.Wcss:F3}");
    foreach (var cluster in kmeans.ClusterSizes)
    {
        Console.WriteLine($"  Cluster {cluster.ClusterId}: {cluster.Size} rows ({cluster.Percentage:F1}%)");
    }
}

// Outliers
Console.WriteLine($"Outliers: {analysis.Outliers!.OutlierCount} rows ({analysis.Outliers.OutlierPercentage:F1}%)");
```

### Selecting analyses

Use `AnalysisOptions` to enable/disable specific analyzers:

```csharp
var options = new AnalysisOptions
{
    IncludeProfiling   = true,
    IncludeDescriptive = true,
    IncludeCorrelation = true,
    IncludeClustering  = false,
    IncludeOutliers    = false,
    IncludeFeatures    = false,
    IncludePca         = false,
    IncludeChangepoints = false,
    CorrelationThreshold = 0.8
};

var analysis = await DataLensEngine.Analyze("data.csv", options);
var json = analysis.ToJson(Section.Correlation); // Single-section JSON
```

## Analysis Modules

### 1. Data Profiling

Per-column overview: type detection, null counts, basic numeric summary.

```csharp
var profile = await DataLensEngine.Profile("data.csv");
Console.WriteLine($"Rows: {profile.RowCount}, Columns: {profile.ColumnCount}");
foreach (var col in profile.Columns)
{
    Console.WriteLine($"{col.Name}: type={col.DataType}, null={col.NullPercentage:F1}%");
}
```

A numeric column's `UnknownCodes` are numbers that may stand for "unknown" or "not applicable": `99` on a scale of 1 to 4, one far-off value that many
rows share, `7777` and `9999` in a single row each. Each has its rows and the ways the cells write it. They are candidates, as a true value can be as far
off: the mean and the extremes of the column are given with them in.

An empty list does not mean that a column has no such code. At most two are looked for at each end, and only where they stand apart from the other
values: `9` after the answers 1 to 6, or a third code such as `6666` below `7777` and `9999`, goes unnamed. Against the codebooks of a health survey
(NHANES 2015-2016, 667 columns with a code for "refused", "don't know" or the like) the profile names 87 % of the codes, and 96 % of what it names is one.

### 2. Descriptive Statistics

Full numeric summary per column: count, mean, median, std, variance, Q1/Q3/IQR, skewness, kurtosis.

```csharp
var analysis = await DataLensEngine.Analyze("data.csv");
foreach (var col in analysis.Descriptive!.Columns)
{
    Console.WriteLine($"{col.Name}: mean={col.Mean:F3}, std={col.Std:F3}, skew={col.Skewness:F3}");
}
```

### 3. Correlation Analysis

- Pearson correlation matrix over numeric columns
- High-correlation pairs auto-filtered by `AnalysisOptions.CorrelationThreshold`
- Cramér's V for categorical associations

```csharp
var corr = analysis.Correlation!;
foreach (var pair in corr.HighCorrelationPairs)
{
    Console.WriteLine($"{pair.Column1} ~ {pair.Column2}: r={pair.Value:F3}");
}
```

### 4. Regression Analysis

Per-feature simple regression against `AnalysisOptions.TargetColumn` — one
`RegressionEntry` per feature.

```csharp
var options = new AnalysisOptions { TargetColumn = "S_OutputPower", IncludeRegression = true };
var analysis = await DataLensEngine.Analyze("data.csv", options);
var regression = analysis.Regression!;
foreach (var entry in regression.Entries)
{
    Console.WriteLine($"{entry.FeatureColumn}: slope={entry.Slope:F4}, R²={entry.RSquared:F4}");
}
```

### 5. Cluster Analysis

K-Means (with auto-K via Gap statistic), DBSCAN, Hierarchical, HDBSCAN.

```csharp
var clusters = analysis.Clusters!;
Console.WriteLine($"Optimal K={clusters.OptimalK}");
if (clusters.KMeans is { } km)
{
    foreach (var cluster in km.ClusterSizes)
    {
        Console.WriteLine($"Cluster {cluster.ClusterId}: {cluster.Size} rows");
    }
}
```

The Gap statistic compares every K from 1 to `MaxClusters`. `OptimalK` of 1 means the table has no clear groups: K-Means and Hierarchical then
keep every row in one cluster, and a `NoClusterStructure` warning says so. `GapValues[k - 1]` is the gap of `k` clusters. `OptimalK` is null when
the Gap statistic could not run; the two then use K=3, which is a default and not a finding.

### 6. Outlier Detection

Isolation Forest, LOF, and Mahalanobis distance.

```csharp
var outliers = analysis.Outliers!;
Console.WriteLine($"Outliers: {outliers.OutlierCount} rows ({outliers.OutlierPercentage:F1}%)");
if (outliers.IsolationForest is { } iso)
{
    Console.WriteLine($"  IsolationForest: the {iso.AnomalyCount} highest-scoring rows ({iso.Contamination:P0} by setting), score > {iso.Threshold:F3}");
}
```

Isolation Forest ranks the rows; it does not decide how many are anomalous. `AnomalyCount` is the share asked for in
`AnalysisOptions.OutlierContamination` (10% by default), so a table without a single outlier has the same count — read `Scores` for how far a row
stands apart. `OutlierCount` counts the rows that at least two of the three methods mark.

### 7. Distribution Analysis

Per numeric column: four normality tests (Kolmogorov-Smirnov, Jarque-Bera, Shapiro-Wilk, Anderson-Darling), skewness and excess kurtosis, and a
shape label (`NormalLike`, `RightSkewed`, `LeftSkewed`, ...).

```csharp
var distribution = analysis.Distribution!;
foreach (var col in distribution.Columns)
{
    Console.WriteLine($"{col.Name}: {col.Shape}, skew={col.Skewness:F2}, kurtosis={col.Kurtosis:F2}, normal={col.IsNormal}");
}
```

### 8. Feature Importance

ANOVA F-test, mutual information, and permutation importance against a target column.
For a numeric target, `report.Univariate` ranks each numeric feature by its Spearman correlation with it. `report.Permutation` is
null when the features nearly determine one another (condition number of 30 or more), and `report.PermutationWithheld` says so.

```csharp
var report = await DataLensEngine.FeatureImportance("data.csv", target: "Machining_Process");
foreach (var feat in report.MutualInfo!.Features.OrderByDescending(f => f.Mi))
{
    Console.WriteLine($"  {feat.Name}: {feat.Mi:F4}");
}
```

`report.Importance` is a structure score (variance and redundancy among the features). It does not read the target.

In a full analysis the same report is `analysis.Features`, switched on by `IncludeFeatures` together with `TargetColumn`.

### 9. Dimensionality Reduction (PCA)

```csharp
var pca = analysis.Pca!;
Console.WriteLine($"Components: {pca.NComponents}, total variance explained: {pca.TotalExplainedVariance:P1}");
for (int i = 0; i < pca.ExplainedVariance.Length; i++)
{
    Console.WriteLine($"  PC{i + 1}: {pca.ExplainedVariance[i]:P1}");
}
```

### 10. Changepoint Detection

PELT-based changepoint detection (multivariate, configurable cost function).

```csharp
var options = new AnalysisOptions
{
    IncludeChangepoints = true,
    ChangepointCost = ChangepointCost.Normal, // mean + variance
    ChangepointMinSegmentLength = 10
};
var analysis = await DataLensEngine.Analyze("timeseries.csv", options);
```

PELT takes the rows of a segment to be independent of one another around one level. A series whose neighbouring values go together, or that rises or falls
slowly, has changepoints found in it though nothing changed, as most readings of a machine do. Look at `TimeSeriesAnalyzer.Autocorrelation` and
`TimeSeriesAnalyzer.Stationarity` (below) before reading a changepoint as a change.

### 11. Time-Series Period, Anomaly Scoring, Autocorrelation and Stationarity

Four primitives over an ordered series, called directly rather than through
`AnalysisOptions`: the order of the observations is the input, and a table has no
notion of which column is time. Neither needs a trained model or a platform math
library.

```csharp
using DataLens.Analyzers;
using DataLens.Models;

double[] series = [.. Enumerable.Range(0, 84).Select(i => (double)(i % 7))];
series[50] += 15;

SeriesPeriod period = TimeSeriesAnalyzer.EstimatePeriod(series);
Console.WriteLine($"period: {period.Period?.ToString() ?? "none"}");      // 7

SeriesAnomalyReport report = TimeSeriesAnalyzer.SpectralResidual(
    series, new SpectralResidualOptions { Threshold = 3.0 });
Console.WriteLine($"anomalies: {string.Join(", ", report.Anomalies)}");  // 50

SeriesAutocorrelation correlogram = TimeSeriesAnalyzer.Autocorrelation(series, maxLag: 14);
Console.WriteLine($"acf at the period: {correlogram.Acf[7]:F2}");         // 0.49, past the 0.21 band

SeriesStationarity tests = TimeSeriesAnalyzer.Stationarity(series);
Console.WriteLine($"ADF rejects a unit root at 5%: {tests.Adf.Levels[1].Rejected}");
Console.WriteLine($"KPSS rejects stationarity at 5%: {tests.Kpss.Levels[2].Rejected}");
```

- `EstimatePeriod` — AutoPeriod (a permutation-thresholded periodogram peak
  confirmed on the autocorrelation function). `Period` is `null` when the series
  has none; that is a finding, not an error. At least 8 observations.
- `SpectralResidual` — spectral residual saliency (Ren et al. 2019): each point's
  `Score`, an `Expected` value with a `Lower`/`Upper` band, and `IsAnomaly`.
  It assumes no period, so a seasonal series does not need one supplied. Options
  left unset take the paper's defaults. At least 12 observations.
- `Autocorrelation` — the autocorrelation function (lags 0 to `maxLag`, with the
  white-noise threshold and Bartlett's per-lag limits, to choose a moving-average
  order) and the partial autocorrelation function (lags 1 to a largest lag below
  half the sample, with its threshold, to choose an autoregressive order). The
  default `maxLag` is the engine's `min(10·log10 n, n − 1)`. At least 4
  observations; a series that does not vary is the engine's degenerate-data error.
- `Stationarity` — the augmented Dickey-Fuller test (H0: a unit root; lags chosen
  by AIC) and the KPSS test (H0: stationary), each with its critical values and
  whether it rejects at each level, around a constant level or, with
  `aroundTrend: true`, a linear trend. The two nulls are opposite on purpose: when
  KPSS rejects and ADF does not, the usual next step is to difference once and test
  again — a choice that stays with the caller. At least 10 observations.

## Missing Values

A numeric cell is missing when it is empty, is not a number, or reads `NaN`. What happens to it depends on what the analysis needs:

| Analysis | A missing value |
|---|---|
| Descriptive statistics, distribution, univariate outliers | is left out of its column |
| Regression, `Features.Univariate`, categorical feature scores | leaves its row out of that pair of columns |
| Correlation, multivariate changepoints | leaves its row out for every column |
| Changepoints of one column | is left out; positions are still rows of the table |
| Outliers (Isolation Forest, LOF, Mahalanobis), clusters, PCA | is filled with the column's median |
| `Features.Importance`, `Anova`, `MutualInfo`, `Permutation` | is filled with the column's median; a row without the target is left out |

Filling keeps every row, and it also makes a column look less spread out and less correlated than it is. The four reports that fill say so in
`Imputation` (null when nothing was filled): the number of cells, and for each column how many, what share and with which value. A column filled
in more than 5% of its rows also raises a `MissingValuesImputed` warning for that analysis.

```csharp
if (analysis.Clusters!.Imputation is { } filled)
{
    foreach (var column in filled.Columns)
    {
        Console.WriteLine($"{column.Name}: {column.Filled} cells ({column.Share:P1}) filled with {column.Value}");
    }
}
```

## Output

DataLens emits results as JSON. Chart / HTML rendering is delegated to renderer
packages (see *Out of Scope*).

```csharp
// Full result
var json = analysis.ToJson();
await analysis.ToJsonAsync("results.json");

// Section-scoped JSON
var corrJson = analysis.ToJson(Section.Correlation);
```

Enumerations are written by name (`"shape": "NormalLike"`, `"method": "Pearson"`, `"category": "SkippedForSize"`).

`Section` members: `Profile`, `Descriptive`, `Correlation`, `Regression`,
`Clusters`, `Outliers`, `Distribution`, `Features`, `Pca`, `Changepoints`.

## Architecture

```
┌──────────────────────────────────────────┐
│           DataLens (C# .NET)             │
│                                          │
│  ┌──────────┐  ┌───────────────────────┐ │
│  │ Analysis  │  │ JSON Serializer       │ │
│  │ Pipeline  │  │  (renderer-agnostic)  │ │
│  │           │  │                       │ │
│  └─────┬────┘  └───────────┬───────────┘ │
│        │                   │             │
├────────┴───────────────────┴─────────────┤
│  ┌──────────────┐  ┌──────────────────┐  │
│  │ FilePrepper   │  │ UInsight (C#)    │  │
│  │ (C# native)   │  │ ↓ FFI            │  │
│  │               │  │ UInsight (Rust)  │  │
│  │ • CSV / JSON  │  │                  │  │
│  │ • DataFrame   │  │ • Statistics     │  │
│  │ • Type detect │  │ • Correlation    │  │
│  │               │  │ • Clustering     │  │
│  └──────────────┘  │ • PCA            │  │
│                    │ • Outlier detect │  │
│                    │ • Regression     │  │
│                    │ • Changepoints   │  │
│                    └──────────────────┘  │
└──────────────────────────────────────────┘
```

## Integration with iyulab Tools

### FilePrepper → DataLens

DataLens uses FilePrepper internally for CSV/JSON/Excel ingestion via `CsvBridge`.
For pre-cleaning, run a FilePrepper pipeline and feed the resulting CSV to
DataLens (or pass a `DataFrame` directly):

```csharp
using FilePrepper.Pipeline;

var pipeline = await DataPipeline.FromCsvAsync("raw_data.csv");
// ... apply FilePrepper transforms ...
var df = pipeline.ToDataFrame();

var analysis = await DataLensEngine.Analyze(df);
```

### DataLens → MLoop

DataLens analysis results can guide MLoop training decisions:

```csharp
var options = new AnalysisOptions { TargetColumn = "target_column", IncludeFeatures = true };
var analysis = await DataLensEngine.Analyze("train.csv", options);

// Top features by ANOVA F-score
var topByAnova = analysis.Features!.Anova!.Features
    .OrderByDescending(f => f.FStatistic)
    .Take(15);

// High-correlation pairs (multicollinearity hints)
foreach (var pair in analysis.Correlation!.HighCorrelationPairs)
{
    Console.WriteLine($"{pair.Column1} ~ {pair.Column2}: r={pair.Value:F3}");
}

// Then proceed to MLoop with confidence:
// mloop train datasets/train.csv target_column --time 120
```

## Scope & Non-Goals

**In Scope:**
- Exploratory data analysis (EDA)
- Statistical profiling and summaries
- Relationship and pattern discovery (correlation, clustering, PCA)
- Outlier and changepoint detection
- JSON output for programmatic consumption
- CSV / JSON ingestion via FilePrepper

**Out of Scope:**
- Data cleaning / transformation (→ [FilePrepper](https://github.com/iyulab/FilePrepper))
- ML model training / prediction (→ [MLoop](https://github.com/iyulab/MLoop))
- Deep learning (CNN, LSTM, Autoencoder)
- Real-time streaming analysis
- Interactive notebook environments
- HTML / chart rendering — pair `AnalysisResult` with a renderer of your choice
  (Plotly.NET, ScottPlot, OxyPlot, or a future companion package such as
  `DataLens.Reports.Plotly`). The core stays JSON-first.

**Available:**
- Encoding auto-detection in `CsvBridge` (FilePrepper 0.7.0+) —
  `new CsvLoadOptions { Encoding = "auto" }` (default) detects BOM and falls
  back to a CP949/EUC-KR/UTF-8 heuristic. Override with explicit codepage
  names (e.g., `"cp949"`, `"euc-kr"`, `"utf-8"`, `"utf-8-bom"`).
  CLI: pass `--encoding cp949` to any command. JSON inputs are UTF-8 per RFC 8259.

Every code block in this README is exercised by `samples/DataLens.Sample`, so
build failures there fail the build. If a snippet here drifts from the actual
API, CI catches it.

## Requirements

- .NET 10.0+
- Dependencies: [`FilePrepper`](https://www.nuget.org/packages/FilePrepper), [`UInsight`](https://www.nuget.org/packages/UInsight)

## License

MIT License — Built by [iyulab](https://github.com/iyulab)
