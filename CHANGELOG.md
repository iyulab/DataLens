# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

Maintained from 0.14.1 onward; earlier releases are recorded by their tags only.

## [Unreleased]

## [0.31.1] - 2027-01-03

### Changed

- Requires UAnalytics 0.36; nothing DataLens uses changed.

## [0.31.0] - 2027-01-01

### Changed

- **Breaking for readers of the JSON: enumerations are written by name.** The shape of a distribution, the method of a correlation and of a
  univariate outlier test, and the category of a warning were numbers (`"shape": 2`), which only the C# types could read and which would have
  changed meaning with the order of the members. They are `"RightSkewed"`, `"Pearson"`, `"SkippedForSize"` now.
- **Breaking: the Gap statistic starts at K=1**, so a table without groups gets `OptimalK` 1 and a `NoClusterStructure` warning. It started at 2 and
  found two or three groups in random noise. `GapValues[k - 1]` is now the gap of `k` clusters (it was `GapValues[k - 2]`), and K-Means and
  Hierarchical keep every row in one cluster when K is 1.
- Requires UInsight 0.48.0. The local outlier factor of a row beside more than `k` identical rows is finite; it was infinite however near
  the row was, which put it ahead of every real outlier.
  Its Gap statistic no longer takes correlated columns for groups; the values in `GapValues` change for every table.
  HDBSCAN no longer splits groups of different density into many small clusters and noise; its labels and probabilities change.
- **Breaking:** `UnivariateOutlierDetector` is gone; the report takes the outliers of a column from UInsight, whose
  `InsightClient.UnivariateOutliers` does the same for an array. `LowerFence`, `UpperFence`, `Center` and `Spread` are null for a column with fewer
  than three values or a single one repeated (they were 0, or that value). `Spread` of Hampel is the MAD itself, not 1.4826 times it.

### Fixed

- `UnknownCodes` left out a common code beside a rare one: `9999` in 128 rows went unnamed because `7777` was in one. One of the two in three rows or
  more is enough now. Values written as nines or sevens only are named from one row on when the outermost is as far from the other values as those
  are wide (`9` after 1 to 5, `777` and `999` after 2.3 to 14). On the codebooks of NHANES 2015-2016 the codes named go from 36 % to 87 %, and 96 % of
  the values named are codes (94 % before).
- Outliers of a single column where half of the values or more are the same: the Tukey and Hampel fences met in one point and every value that
  differed was an outlier. They are set from the mean absolute deviation there, and `SpreadMeasure` says so.
- `OptimalK` is null when the Gap statistic could not run, as documented. It was 3, the default the other methods go on with.

## [0.30.1] - 2026-12-29

### Changed

- Requires UInsight 0.46.0.

### Fixed

- `KsPValue` of the distribution report is the p-value of the Lilliefors test, which fits the mean and the standard deviation to the column as the
  test does. The former one hardly ever rejected: 5% of normal columns should fall below 0.05, and none did. Non-normal columns were passed too
  often. `KsStatistic` is the same; `IsNormal` can change.

## [0.30.0] - 2026-12-29

### Added

- **The analyses that fill missing values say so.** `Outliers`, `Clusters`, `Pca` and `Features` carry `Imputation`: how many cells were filled
  with the column's median, and for each column the count, the share and the value. A column filled in more than 5% of its rows raises a
  `MissingValuesImputed` warning, and the command line prints a line above the result. The README lists what every analysis does with a missing value.
- `IsolationForestReport.Contamination`, the share of rows marked. `AnomalyCount` follows from it and is not a finding; the README, the sample
  and the command line now say so.

### Changed

- Requires UInsight 0.45.0 and UAnalytics 0.34.0.
- **Changepoints are reported less readily** with the automatic penalty (`ChangepointPenalty = 0`), which now counts the place of a change as a
  parameter. Of 500 values of noise in which nothing changes, 4% of the series are said to change with `ChangepointCost.L2`; it was 77%. Weak changes found before may
  no longer be found. A penalty given as a number is taken as before.
- `AnalysisOptions.ChangepointMinSegmentLength` is a `uint?`, `null` by default: the shortest segment is then 2 values with `ChangepointCost.L2` and
  5 with `Normal`. It was 2 with both, and with `Normal` two values close together by chance were taken for a change of variance.

### Fixed

- **The marks of the outlier detectors stand at the right rows.** `IsolationForest.Anomalies`, `Lof.Anomalies` and `Mahalanobis.Anomalies` were
  `true` at other rows than the ones whose score is past the threshold, and `OutlierCount` and `OutlierPercentage`, counted from them, were wrong
  too. Scores, distances, thresholds and the count of each detector were right.
- `ClusterReport.GapValues[k - 2]` is the gap of `k` clusters, as documented. The array held cluster numbers in between and lacked the later gaps.

## [0.29.0] - 2026-12-27

### Added

- **Parquet, JSON Lines, SVMlight and every workbook extension load** (`.parquet`, `.jsonl`, `.ndjson`, `.svm`, `.xlsm`, `.xltx`, …). The list
  of readable extensions is FilePrepper's; DataLens kept a shorter copy of it and refused these files.
- `datalens importance` prints the ranking of categorical features, which only the JSON carried.

### Changed

- Requires FilePrepper 0.18.
- Requires UAnalytics 0.33 (Kaplan-Meier survival, overdispersion in short-run charts); nothing DataLens uses changed.
- Requires UInsight 0.44.0. Permutation importance is scored with a ridge regression whose penalty is chosen by generalized
  cross-validation, so its values differ from before; it is still withheld when the numeric features nearly determine one another.
- `AnalysisOptions.DbscanRowThreshold` is 500,000 rows by default (was 50,000): a table between the two now gets a DBSCAN report. UInsight
  0.44.0 no longer meets every neighbour of every point. On standardized synthetic tables of 7 columns, 500,000 rows take 14 to 17 s, where
  50,000 took 31 s.

### Fixed

- **A changepoint is reported at its row of the table when the column has missing values.** Missing values are set aside before the search, and
  the position came back counted without them: with 40 empty cells ahead of it, a change at row 120 was reported at row 80, with no warning.
  `Changepoints`, `SegmentSummary.Start` and `End`, and the multivariate result are now rows of the table (0-based);
  `SegmentSummary.Length` is the number of values, so it is smaller than `End - Start` where values are missing.
- A numeric cell that reads `NaN` is a missing value in correlation, regression and changepoint detection, as it already was elsewhere. One such
  cell removed the whole analysis from the result (with a warning).
- **`datalens importance` no longer opens with a chart of scores that never read the target.** The chart headed "Importance Scores" is a
  structure score (variance and redundancy among the features), so a column of noise could stand first above a ranking that put it last. The
  rankings against the target now come first, and the chart comes last under the name "Structure score".

## [0.28.0] - 2026-12-20

### Added

- **`FeatureReport.Univariate` ranks every numeric feature by its Spearman correlation with a numeric target**, each on the rows where
  both are present, with no value filled in.
- `PermutationSummary.Metric` names the unit of the importance (the fall in R²).
- **The profile names numbers that may stand for "unknown"** (`ColumnProfile.UnknownCodes`): one value, or the last two, at an end of a numeric column, further off
  than three times the range of all the others (once, for `9`, `99`, `999` …), in at least three rows and under half of them. Such a code is read as a
  number by every statistic and model, and nothing said it was there. The profile of a plain CSV file now reads the file a second time for this.

### Changed

- Requires FilePrepper 0.17.
- ***Breaking*: permutation importance is not given for numeric features that nearly determine one another** (condition number of 30 or
  more: a first, a last and their difference; a total beside its parts). The fit behind it gives such columns large coefficients that
  cancel, and shuffling one column breaks the cancelling: columns that say nothing about the target came first, with scores many times
  the R² they are a share of. `FeatureReport.Permutation` is then null and `FeatureReport.PermutationWithheld` says why; read
  `FeatureReport.Univariate` for the ranking.

## [0.27.1] - 2026-11-23

### Changed

- Requires FilePrepper 0.15 (reads JSON Lines files and macro-enabled workbooks as tables, and refuses a zip that is no table instead of reading its bytes as text); no DataLens call changed.

### Fixed

- **A column that is independent of a categorical target no longer outranks a real weak driver in `CategoricalMutualInfo`.** The bias correction was the Miller-Madow term, an asymptotic estimate that falls short when a column has about as many levels as rows: a column of 400 random values over 600 rows scored about 0.10 nat against an unrelated target, three times what a genuinely (weakly) related four-level column scored, and the same held for 4,000 levels over 6,000 rows. The score now subtracts the chance level - the exact expectation of the plug-in estimate over every way of pairing the two columns' rows (a hypergeometric sum, no sampling or seed) - so an unrelated column lands near zero however sparse it is.

## [0.27.0] - 2026-11-19

### Changed

- Requires UAnalytics 0.31 (Hotelling T² charts); nothing DataLens uses changed.

### Added

- **Categorical features are scored against a categorical target.** `FeatureReport.CategoricalMutualInfo` ranks every categorical column by its mutual information (nats) with the target, computed on the contingency table with a Miller-Madow bias correction (a column with a different value on every row no longer tops the list). The native analyses read a numeric matrix, so a table whose features were all categories returned an empty report and no ranking; the result is also kept when the table has fewer than two numeric columns. It is a different estimator from `MutualInfo`, so the two are not on one scale.
- **Categorical features are scored against a numeric target.** `FeatureReport.CategoricalCorrelationRatio` gives each categorical column the share of the target's variance its values explain (the correlation ratio, adjusted for the degrees of freedom the levels use, so a column with a distinct value on every row scores 0). The permutation importance of a numeric target reads numeric columns only, so a regression table's categorical features had no score. A different quantity from `CategoricalMutualInfo` (which is for a categorical target); report them apart.

### Fixed

- **A numeric column that is missing in every row no longer takes the feature analyses down with it.** `DataAdapter.ToImputedMatrix` fills a missing value with the column's median; a column with no value at all has none, so it stayed NaN and `FeatureImportance`, `Anova` and `MutualInfo` each failed (`features[4][0] is not a finite number`, `column 'f4' has 10147 missing values`) - one empty column lost three analyses. Such a column is now filled with 0, a constant that the analyses read as a column without variance.

## [0.26.0] - 2026-11-16

### Added

- `AnalysisOptions.DbscanRowThreshold` (default 50,000 rows, `0` = no threshold): DBSCAN is skipped above it, with a `SkippedForSize` warning and `ClusterReport.Dbscan` null, as HDBSCAN is above `HdbscanRowThreshold`. DBSCAN meets every neighbour of every point, so on a dense standardized table its time grows about as the square of the rows whatever the columns (7 columns: 5 s at 20,000 rows, 31 s at 50,000, 146 s at 100,000 on a synthetic five-cluster table; UInsight 0.43.1) and it had no row threshold. A table of more than 50,000 rows no longer gets a DBSCAN report unless the threshold is raised.

### Changed

- Requires UInsight 0.43.1: the same results, from a faster nearest-neighbour search and a faster HDBSCAN.
- Requires UAnalytics 0.30.0 (short-run control charts); nothing DataLens uses changed.
- The local outlier factor runs on a table of up to 12 numeric columns whatever the work (was 7), as measured against UInsight 0.43.1: on 100,000 rows it takes 7 s at 7 and 8 columns, 16 s at 10, 26 s at 12 and 36 s at 14 - 12 columns cost what 7 did before. A table of more than 12 columns past `PairwiseWorkThreshold` still skips it with a `SkippedForSize` warning. The exemption of DBSCAN, HDBSCAN, the silhouette and the multivariate change points stays at 7 columns: DBSCAN's cost follows the neighbours a point has (146 s at 7 columns, 89 s at 8, 69 s at 12 on 100,000 standardized rows), not the columns.

## [0.25.0] - 2026-11-14

### Added

- `AnalysisOptions.PairwiseWorkThreshold` (rows² × columns, default 2×10¹⁰) and `GapStatisticMaxRows` (default 5,000).
  The row thresholds were set for a handful of columns, so a table of 200 columns paid twenty times the work under
  the same row count: 20,000 rows by 200 columns took over 20 minutes to analyse (DBSCAN 65 s, silhouette 64 s,
  HDBSCAN 4 min, multivariate change points 6 min, the gap statistic 2 min, the local outlier factor 3 min). Above
  the work threshold, with more than 7 columns (fewer are answered by a k-d tree), the local outlier factor,
  DBSCAN, HDBSCAN, the silhouette and the multivariate change points are skipped and a `SkippedForSize`
  warning says which and why; the gap statistic reads up to `GapStatisticMaxRows` evenly spaced rows and says so.
  The same table now takes about 90 s. A threshold of 0 keeps the unconditional run.

### Changed

- Requires UAnalytics 0.29.0, which carries the fixes of u-analytics 0.35.0 and u-numflow 0.16.3: the median-rank
  regression no longer tells identical failure times apart by rounding noise, and the normal tails, the Weibull and
  exponential distributions at small probabilities and the quantiles behind the limits and p-values keep their digits.

- Requires UInsight 0.43.0. Its k-d tree searches skip far more cells and DBSCAN and the silhouette no longer hold an
  `n × n` structure, so the exemption of the all-pairs guard extends from 6 to 7 columns (the local outlier factor on 100,000 rows takes
  7.6 s at 5 columns, 16 s at 6, 28 s at 7 and 42 s at 8); the silhouette of 20,000 rows that needed 3 GB now needs 6 to 36 MB.

- **BREAKING: `AnalysisOptions.LofWorkThreshold` (0.24.0) is removed; the local outlier factor is guarded by `PairwiseWorkThreshold`.**
  Two thresholds of the same shape (rows squared times columns) for five analyses that cost the same way were one too many. The
  differences to carry over: the default is 2×10¹⁰ rather than 4×10¹⁰, and a table of 7 columns or fewer is no longer stopped by the
  work (a k-d tree answers it - the local outlier factor on 100,000 rows takes 5 s at 4 columns, 17 s at 5 and 31 s at 6; on 1,000,000 rows
  by 4 columns 113 s), so LOF now also runs on a narrow table of more than 100,000 rows, while a wider one is skipped at about 20,000
  rows by 50 columns (the tree stops helping there: 109 s for 100,000 rows by 8 columns, 385 s by 12, 526 s by 16). Migrate `LofWorkThreshold = n` to
  `PairwiseWorkThreshold = n`, or to `0` to keep the unconditional run.

### Fixed

- The structural feature summary (scores, condition number, highly correlated pairs, low-variance count) no longer
  counts a numeric target as one of its own features. With `AnalysisOptions.TargetColumn` naming a numeric column, the
  target was ranked among the features and its pair with the feature that predicts it was reported as multicollinearity
  (a condition number above 1,000 when the target is a near copy of one column). The summary is now about the other
  columns; with no target named nothing changes.

## [0.24.0] - 2026-11-09

### Changed

- Takes FilePrepper 0.14.0 (CSV reading and writing on CsvHelper 34): a semicolon-, tab- or pipe-delimited file named `.csv` is read with its own delimiter (it was read as one column), a header name that holds a comma or a quote is written quoted, and a quoted cell with a line break no longer hides a file's delimiter.
- **BREAKING: `AnalysisOptions.LofRowThreshold` is replaced by `LofWorkThreshold`.** LOF is skipped by the work it costs - rows squared times numeric columns -
  not by the row count alone. A row threshold let a wide table through: with 20,000 rows LOF took 11 s at 25 columns, 30 s at 50, 75 s at 100 and 184 s at
  200 (10,000 rows by 200 columns: 36 s; 50,000 rows by 12 columns: 28 s), so the outlier analysis of a 200-column file took 3 minutes where it needs 3.7 seconds
  without LOF. The default, 40 000 000 000, is the largest narrow table the old default let through (100,000 rows by 4 columns, 5 s) and
  now also stops at about 20,000 rows by 100 columns and 14,000 rows by 200. A skipped LOF reports `WarningCategory.SkippedForSize` as before, `OutlierReport.Lof`
  is `null` and the ensemble needs the other two algorithms to agree; `0` keeps the unconditional run. Migrate a caller that set `LofRowThreshold = n`
  to `LofWorkThreshold = n * n * columns`, or to `0`.

## [0.23.2] - 2026-11-08

Takes UInsight 0.42.0 and UAnalytics 0.28.0.

### Fixed

- Feature importance of a wide table no longer grows with the cube of the number of columns (20,000 rows by 200
  columns took over 4 minutes, now about a second), and the variance inflation factors it reports no longer
  collapse to 1 when two columns are copies of each other or one is constant.
- The dominant period, the stationarity tests and long autocorrelations of a long series take roughly a fifth to a
  tenth of the time they did (100,000 points: period 10 s to 4 s, ADF 19 s to 1 s), and the work stays linear in
  memory.

## [0.23.1] - 2026-11-02

### Fixed

- ANOVA feature results carried the wrong column names: each was named after its place in the p-value order rather
  than its own column. Takes UInsight 0.41.0, which reports each feature's column.
- With a target column that has empty cells, the rows without a target were dropped from the target but kept in the
  feature matrix, so the remaining targets were paired with the wrong rows (ANOVA, mutual information, permutation
  importance). Such rows now leave the matrix too.

## [0.23.0] - 2026-11-02

### Changed

- Change points, the dominant period, spectral-residual anomaly scores, the autocorrelation functions and the
  stationarity tests now come from UAnalytics 0.27.0 (a new dependency), the package that owns these single-series
  algorithms. UInsight 0.40.0 no longer exposes them. The results are the same. `TimeSeriesAnalyzer`'s engine errors
  are now `UAnalytics.AnalyticsException` (its `ErrorCode` is the engine's reason, e.g. `degenerate_data`)
  instead of `UInsight.InsightException`. `AnalysisWarning` gains `UpstreamCode`, the engine's reason for either
  engine.
- `ChangepointRowThreshold` (20,000 rows) now skips only the detections that stay quadratic in the rows on a series
  without changes: the multivariate run, and the per-column runs with `ChangepointCost.Normal`. Per-column L2 PELT
  always runs, because UAnalytics 0.27 prunes it by the segment mean (50,000 rows in about 0.1 s, the same change
  points).

## [0.22.0] - 2026-11-02

### Changed

- Takes UInsight 0.39.0. Its LOF finds neighbours through a k-d tree (about 50 times faster at 25,000 rows, the same
  scores) and its HDBSCAN runs in memory linear in the rows, so `LofRowThreshold` rises from 20,000 to 100,000 and
  `HdbscanRowThreshold` from 10,000 to 20,000.

### Fixed

- HDBSCAN and hierarchical clustering ran on every data set whatever its size, and both need memory
  that grows with the square of the rows (hierarchical: about 10 GB at 50,000 rows; HDBSCAN: about
  40 GB), so a large file failed or exhausted the machine. They are now skipped above
  `AnalysisOptions.HdbscanRowThreshold` and `HierarchicalRowThreshold` (10,000 rows each, `0` = no
  limit) and the report says so with a `SkippedForSize` warning, as for LOF and change points.

## [0.21.1] - 2026-11-02

### Fixed

- **A header written as letters (NFD) is named in the whole form on both routes.** A Korean syllable written whole and the same syllable written as its letters — the form macOS gives many files — are one text. The loader (FilePrepper 0.13.2) puts a header in the whole form; the path route handed the file to the engine, which reports the bytes it reads, so one file's column was named in letters by the path route and in syllables by the loader. A header that is not in its whole form now goes the loader's way.

- **Label indices and the values of a categorical pair are ordered ordinally, not by the machine's culture.** `ToLabels` numbered a column's distinct values in the current culture's sort order and the categorical-association analysis ordered a pair's values the same way, so the same file gave different label indices on a machine whose culture sorts `a` and `B` differently. Both sort ordinally now.

- **A file of one column with an empty line between its rows is profiled the same on both routes.** The engine, reading the file itself, counted each
  empty line as a row of missing values (59 rows and a column "10% missing" for a file of 60 lines of which six were empty), while the loader skips them
  (54 rows, none missing). A file with an empty line before its last row now goes the loader's way; empty lines after the last row were already read
  the same by both and still go by path.

### Changed

- **FilePrepper 0.13.2.** A file whose header names a column twice, and an empty file, are refused by the loader (an `InvalidDataException` naming the repeated columns) instead of being read with one of the columns gone; cells and column names are read in NFC, so a table written as Korean letters (NFD) profiles as the same text as the table written as syllables; a cell is a number only if it is a plain finite number (`1,200`, `NaN`, `Infinity` are not), and a date keeps the clock it was written with.

- **Local outlier factor and change-point detection are skipped above 20,000 rows, and the report says so.** Both are quadratic in the rows -
  with four numeric columns LOF takes 5 s at 20,000 rows and 32 s at 50,000, PELT 1.4 s and 10 s - and both ran by default, so an analysis of
  a large file took minutes to hours for results the caller often never read. `AnalysisOptions.LofRowThreshold` and `ChangepointRowThreshold`
  (default 20,000, like `SilhouetteRowThreshold`) set the row count above which each is skipped; `0` keeps the unconditional run. A skipped analysis
  adds an `AnalysisWarning` of the new category `WarningCategory.SkippedForSize`, `OutlierReport.Lof` is `null`, and the ensemble outlier count then
  needs the other two algorithms to agree. Callers that want either on a large frame set its threshold to `0`.
- The command-line tool builds on System.CommandLine 3.0.0-rc.3 (it was on preview 7), the
  release-candidate line that leads to the stable 3.0.

- **The package ships its XML documentation.** The library carried doc comments in the source but never generated the `.xml` file, so IntelliSense and any reader of the
  package saw none of them. The file is generated now. A public member without a summary is still allowed (about 240 have none), but a comment the compiler
  reports as malformed fails the build: four were fixed (an unescaped `&`, and three references that pointed at nothing).

## [0.21.0] - 2026-10-29

### Added

- `TimeSeriesAnalyzer.Autocorrelation` — the autocorrelation function (lags 0 to
  `maxLag`, with the white-noise threshold and Bartlett's per-lag limits) and the
  partial autocorrelation function (lags 1 to a largest lag below half the sample,
  with its threshold), the evidence for choosing a moving-average and an
  autoregressive order. Needs at least 4 observations.
- `TimeSeriesAnalyzer.Stationarity` — the augmented Dickey-Fuller test (H0: a unit
  root) and the KPSS test (H0: stationary), each with its statistic, lags, critical
  values and the levels it rejects at, around a constant level or a linear trend
  (`aroundTrend`). Needs at least 10 observations. Which differencing to apply is
  left to the caller.

### Changed

- Depends on `FilePrepper` 0.13.1 (from 0.13.0), which moves to `Microsoft.Extensions.*` 10.0.14.
- Depends on `UInsight` 0.38.0 (from 0.36.2; 0.38.0 adds an STL decomposition that
  `DataLens` does not expose): through 0.37.0 its CSV parsing holds each field
  once instead of twice (peak memory for profiling a 1,000,000-row, 6-column file
  falls about threefold), its low-variance count no longer depends on the data's
  unit, and `ProfileCsv` failures carry the engine's error code. It also adds
  ACF/PACF and the ADF and KPSS tests, which `TimeSeriesAnalyzer` now exposes.
- `DataLensEngine.Profile(path)` with default load options hands a plain
  comma-separated UTF-8 `.csv` to the engine (`ProfileCsvFile`), which reads the
  file itself: the file is no longer loaded into a frame and written back out as one
  CSV string first. The report is the same. A file that is not plainly that — a
  byte-order mark, another delimiter or encoding, a quoted, padded, blank or
  repeated header name, another extension or format, or a row the engine
  refuses — is loaded as before. Measured in a host process profiling a
  1,000,000-row, 6-column file, peak memory goes from about 1.0 GB (with the
  UInsight 0.37.0 saving) to about 0.5 GB, and the run takes less than half the time.

## [0.20.0] - 2026-10-26

### Changed

- A CSV or TSV is read straight into FilePrepper's column-held frame (FilePrepper 0.13.0), and descriptive statistics
  are computed from each column rather than from a pipeline copy of the table. Loading a 22 MB, million-row CSV took
  1.5 GB and now takes 360 MB; profiling it took 2.0 GB and now takes 1.2 GB — most of what remains is the native
  profiler's.

### Fixed

- Numbers are read in the invariant culture when columns are classified and turned into arrays. On a comma-decimal
  machine (de-DE) the cell `1.5` was read as 15, so every statistic and model over it was off by a power of ten.

## [0.19.2] - 2026-10-21

### Fixed

By way of `UInsight` 0.36.1 and 0.36.2 — numeric columns in a small unit (values near 1e-9) are now
analysed as they would be in any other unit:

- The correlation section's condition number is no longer reported as infinite, and the regression
  section's VIFs are no longer NaN (or the regression refused).
- PCA no longer reports explained-variance ratios of 0, the Mahalanobis outlier section no longer
  refuses every column as near-zero variance, and permutation importances are no longer 0.
- KMeans without a seed ran every restart from the same seed, so the extra restarts changed nothing;
  each restart now starts from its own seed. A clustering can differ from before, never with a higher
  within-cluster sum of squares.

### Changed

- Depends on `UInsight` 0.36.2 (by way of 0.36.1).
- Depends on `FilePrepper` 0.11.1, whose dependency graph already carries
  `System.Security.Cryptography.Pkcs` and `.Xml` 10.0.13. The direct
  references DataLens held to lift those two packages past their advisories
  are removed; the resolved versions are unchanged.

## [0.19.1] - 2026-10-18

### Changed

- Depends on `UInsight` 0.36.0 (by way of 0.35.0). Neither changes what a
  report says: their additions (`lof` by contamination, regression fitted
  values and residuals, the reason a normality test is absent) are in
  u-insight's WebAssembly and Rust API, the C functions DataLens calls keep
  their behaviour, and DataLens computes its univariate Hampel fences itself.

## [0.19.0] - 2026-10-16

### Changed

- Depends on `UInsight` 0.34.0 (by way of 0.33.0, which added `GetCodes()`,
  not called here). Two changes reach a report:
  - **Mahalanobis outliers** are judged against the distance's exact law
    (a scaled Beta, not χ²): on small samples more rows are flagged — the
    χ² threshold flagged far fewer than its level said, and with few rows
    none at all. Mahalanobis now needs at least `columns + 2` rows; below
    that the analyzer reports a warning instead of a result.
  - **Profiling**: a column's `StdDev` is `null` when the data does not
    define it (a single value), not `NaN`; `Mean` / `StdDev` / `Min` / `Max`
    stay `null` for a non-numeric column.

## [0.18.8] - 2026-10-15

### Changed

- Depends on `UInsight` 0.32.1 and `FilePrepper` 0.11.0 (was 0.7.4).

### Security

- `System.Security.Cryptography.Pkcs` and `System.Security.Cryptography.Xml`, which
  `FilePrepper` brings in through `EPPlus` at 10.0.10, are lifted to 10.0.13 — past
  the denial-of-service advisories GHSA-846f-f764-76mx, GHSA-2fmv-rv2c-59x7 (Pkcs)
  and GHSA-7hqp-7c5m-4vq6 (Xml), all fixed in 10.0.13.

## [0.18.7] - 2026-10-14

### Changed

- Depends on `UInsight` 0.32.0.

## [0.18.6] - 2026-10-13

### Changed

- Depends on `UInsight` 0.31.0.

## [0.18.5] - 2026-10-13

### Changed

- Follows `UInsight` 0.30.0. An analysis the engine refuses now carries a precise
  reason in the warning: too few rows is "insufficient data" (with the rows needed)
  rather than "degenerate data", an option outside its range names its bounds, and
  empty input is reported as such.

## [0.18.4] - 2026-10-08

### Fixed

- Follows `UInsight` 0.29.1, which loads the right native library on Linux arm64 and
  Intel macOS when the application is built without a runtime identifier.

## [0.18.3] - 2026-10-07

### Changed

- Follows `UInsight` 0.29.0: a row whose length differs and a non-finite cell are
  refused with their position. DataLens imputes missing
  values before the multivariate analyses, so its output is unchanged.
- Runs on `linux-arm64`: `UInsight` 0.29.0 carries a native library for it.

## [0.18.2] - 2026-10-07

### Changed

- Depends on `UInsight` 0.28.0 (from 0.26.0). DataLens's own analyses and
  reports are unchanged: the UInsight surfaces that moved (statistical process
  control, moved to UAnalytics in 0.27.0; distribution fitting's candidates in
  0.28.0) are ones DataLens does not call.

## [0.18.1] - 2026-10-03

### Changed

- Depends on `UInsight` 0.26.0. Its `InsightException` adds `Reason` and
  `Details` (the refusal's code and fields). Some analyses now refuse input
  they used to adjust: `lof` a `k` outside 1..=n-1, `gap_statistic` a `k_max`
  above the number of points, `permutation_importance` a NaN target. The
  cluster analyzer bounds its gap-statistic search by the row count itself,
  so small datasets cluster as before.

## [0.18.0] - 2026-10-01

### Added

- `SeriesAnomalyPoint.NearEdge` -- whether a point lies within a few places of
  either end of its batch, where the transform's boundary handling moves the
  saliency most. A position, not a verdict: a real anomaly there is still
  `IsAnomaly`.

### Changed

- Depends on `UInsight` 0.24.0. Its C# surface and the native analyses it calls
  are unchanged; the release changed the library's WebAssembly binding.

## [0.17.1] - 2026-09-30

Depends on `UInsight` 0.23.1 (0.23.0 before), whose HDBSCAN refuses
`min_samples` above the number of points and returns all noise when
`min_cluster_size` exceeds it -- both used to come back as one cluster holding
every point.

### Fixed

- **A clustering, feature, distribution, regression or changepoint step that
  fails is reported in `warnings` instead of being dropped silently.** The
  report field stays empty as before (or, for the gap statistic, K falls back
  to 3), and an `AnalysisWarning` names the step, the affected columns where
  there are any, and the engine's error category.

## [0.17.0] - 2026-09-29

### Changed

- **`AnalysisOptions.ChangepointCost` is a `ChangepointCost` enum**
  (`L2` or `Normal`) instead of a `uint` code. Code that assigned a number no
  longer compiles; write `ChangepointCost.Normal` for what was `1`.
- Built on UInsight 0.23.0 (0.22.0 before). Two of its changes reach DataLens
  reports:
  - K-means and HDBSCAN clusters are numbered by first appearance (the first
    row is in cluster 0), as DBSCAN and hierarchical clusters already were.
    The grouping is unchanged; the numbers attached to it can differ.
  - Permutation importance no longer depends on column order or names, so its
    scores for the same seed differ from earlier versions.

### Fixed

- **The hierarchical clustering report used single linkage, not Ward.** The
  analyzer passed the linkage code `0` — single linkage — under a comment
  saying Ward. Single linkage chains clusters together through intermediate
  points, so `Hierarchical` in the cluster report could differ markedly from
  the Ward result it claimed to be. It now requests `Linkage.Ward`, which
  UInsight 0.23.0 makes a named value instead of a number.

## [0.16.0] - 2026-09-25

### Changed

- `TimeSeriesAnalyzer.SpectralResidual` no longer keeps its own copy of the
  engine's option rules. An option out of range is still refused with an
  `ArgumentException` whose message starts with the option's name, but the
  rule in it is now the engine's, and the engine's `InsightException` is its
  `InnerException`. This layer checks only that a count is not negative,
  which the engine's unsigned type cannot hold.
- UInsight 0.21.0 -> 0.22.0: the Mahalanobis threshold is the exact
  chi-squared quantile (with one or two variables it was 1.9 % low, so
  `OutlierAnalyzer` flags slightly fewer points there), and `BatchSize = 0`
  is refused rather than running as a single batch.

## [0.15.0] - 2026-09-20

### Added

- `TimeSeriesAnalyzer` — two primitives over an ordered series: `EstimatePeriod`
  (the dominant period, or none) and `SpectralResidual` (a per-point anomaly score
  with an expected value and band, and the flagged indices). Both run on UInsight's
  own transform, so they work on every platform UInsight ships for, and neither
  takes a trained model. The results are DataLens types (`SeriesPeriod`,
  `SeriesAnomalyReport`); UInsight types do not appear in the signatures. An option
  out of range is refused with an `ArgumentException` naming that option.

### Changed

- The publish workflow checks for this version's changelog heading before it
  packs anything, instead of leaving that to CI, which runs beside it.

## [0.14.3] - 2026-09-17

### Fixed

- The `DataLens.CLI` package now carries the README, so its package page has a
  description like the library package does.

### Changed

- UInsight 0.20.1 (the code of 0.20.0, which never became installable on nuget.org).
  **This one reaches results DataLens shows.** The Jarque-Bera
  statistic was computed from the bias-adjusted skewness and kurtosis, where the
  test it cites uses the plain moment ratios, and its p-value lost the tail
  beyond a statistic of about 74. `ColumnDistribution.JbStatistic` and
  `JbPValue` are passed straight through, so both change; and because a column
  is called normal only when no test rejects, a Jarque-Bera p-value that moves
  across the significance level flips `IsNormal`, and with it `Shape`. Expect
  distribution sections to differ from 0.14.2 on data near the threshold.
- UInsight 0.19.0. The Mahalanobis outlier threshold now comes from an exact normal
  quantile (it was accurate to 4.5e-4), so flagged distances can differ in their
  trailing digits; the Box-Cox capability call it adds options to is not one
  DataLens reaches.
- UInsight 0.18.0. Nothing DataLens calls changed: the version adds period
  estimation and spectral residual anomaly scoring, which DataLens does not
  reach.
- UInsight 0.17.0. Nothing DataLens calls changed: the version reports only
  long-term capability indices when no within sigma is supplied and adds the
  charts' `SigmaHat`, neither of which DataLens reaches.
- UInsight 0.16.0. None of the charts DataLens calls changed; the new version
  takes subgroup sizes up to 25 and rejects a chart row it cannot use instead of
  skipping it.

## [0.14.2] - 2026-09-10

### Changed

- Track `UInsight` 0.15.0, which follows `u-analytics` 0.8. Nothing in this
  library's own surface changes; the pin moves so the dependency does not sit on
  an older snapshot while looking current.
- Re-synchronised the `UInsight` dependency with its latest published release.

### Added

- Security policy, contribution guide, and issue templates.
- NuGet security audit gate in CI: package advisories are warnings locally and
  errors in the audit pipeline.

## [0.14.1] - 2026-08-29

- Baseline for this changelog.
