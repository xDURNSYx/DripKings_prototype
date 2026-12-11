using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// Writes the demand log out as the spec's CSV, so a 180-day run can be charted outside
    /// Unity without a build.
    ///
    /// The schema is the spec's, column for column:
    /// <c>day,customer_id,event,part,qty,price,cost,margin,wait_days,loss_reason</c>. A lost
    /// sale leaves the three money columns blank rather than writing zeros, because a zero
    /// margin and no transaction are different facts and a chart that cannot tell them apart
    /// will average the empties into the revenue line.
    ///
    /// Rows are written, never cleared. Nothing here reads the file back, so a writer that
    /// flushed and emptied the log would leave the metrics computable only until the first
    /// flush — and <see cref="DemandMetrics"/> takes rows, not files. The caller decides when
    /// to call <see cref="ShopDemand.ClearRows"/>, and a long tuning run that needs to bound
    /// memory should compute its summary before it does.
    ///
    /// Newlines are <c>\n</c> and numbers are invariant-culture, so the same run produces a
    /// byte-identical file on any machine and a diff between two tuning passes is readable.
    ///
    /// In-game credits only. The columns record simulated credit flow; there is no exchange,
    /// no convertibility and no real-world value in any of it.
    /// </summary>
    public static class DemandCsv
    {
        /// <summary>The spec's header line, column for column.</summary>
        public const string Header =
            "day,customer_id,event,part,qty,price,cost,margin,wait_days,loss_reason";

        /// <summary>The file the run dumps to, next to the save.</summary>
        public const string FileName = "demand-log.csv";

        /// <summary>The line separator, fixed rather than platform-dependent.</summary>
        public const string NewLine = "\n";

        /// <summary>
        /// Where the log is written by default: the save folder Unity gives the project.
        /// PlayerPrefs itself is the Windows registry, so "next to the save" is the save
        /// directory rather than literally the same file.
        /// </summary>
        public static string DefaultPath =>
            Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>One row as a CSV line, with no trailing newline.</summary>
        public static string FormatRow(ShopDemand.Row row)
        {
            bool lost = row.Event == ShopDemand.EventLostSale;
            var line = new StringBuilder(96);
            line.Append(Number(row.Day)).Append(',');
            line.Append(Field(row.CustomerLabel)).Append(',');
            line.Append(Field(row.Event)).Append(',');
            line.Append(Field(row.PartName)).Append(',');
            line.Append(Number(row.Quantity)).Append(',');
            line.Append(lost ? string.Empty : Number(row.Price)).Append(',');
            line.Append(lost ? string.Empty : Number(row.Cost)).Append(',');
            line.Append(lost ? string.Empty : Number(row.Margin)).Append(',');
            line.Append(Number(row.WaitDays)).Append(',');
            line.Append(Field(row.LossReason));
            return line.ToString();
        }

        /// <summary>The whole file as text: the header, then one line per row, each terminated.</summary>
        public static string Build(ShopDemand.Row[] rows) => Build(rows, true);

        /// <summary>
        /// The rows as text, with or without the header, each line terminated. Terminated
        /// rather than joined so that appending a second batch cannot splice two rows into one
        /// line, which is the failure a half-written log is most likely to produce.
        /// </summary>
        public static string Build(ShopDemand.Row[] rows, bool includeHeader)
        {
            var text = new StringBuilder(1024);
            if (includeHeader) text.Append(Header).Append(NewLine);
            if (rows != null)
                foreach (ShopDemand.Row row in rows)
                    text.Append(FormatRow(row)).Append(NewLine);
            return text.ToString();
        }

        /// <summary>Writes the live log to <see cref="DefaultPath"/>, replacing what was there.</summary>
        public static bool TryWriteLog(out string path)
        {
            path = DefaultPath;
            return TryWrite(ShopDemand.CopyRows(), path);
        }

        /// <summary>
        /// Writes rows to a file, header and all, replacing what was there. Returns false on a
        /// bad path or an IO failure and leaves the log untouched: a tuning sweep losing its
        /// rows because a chart tool held the file open would be a worse outcome than a sweep
        /// that reports it could not write.
        /// </summary>
        public static bool TryWrite(ShopDemand.Row[] rows, string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                EnsureDirectory(path);
                File.WriteAllText(path, Build(rows, true), new UTF8Encoding(false));
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("DemandCsv could not write " + path + ": " + exception.Message);
                return false;
            }
        }

        /// <summary>Appends the live log to <see cref="DefaultPath"/>, keeping earlier rows.</summary>
        public static bool TryAppendLog(out string path)
        {
            path = DefaultPath;
            return TryAppend(ShopDemand.CopyRows(), path);
        }

        /// <summary>
        /// Appends rows to a file, writing the header only when the file is absent or empty, so
        /// a run dumped in several batches reads as one table rather than one with a header
        /// buried in the middle of it.
        /// </summary>
        public static bool TryAppend(ShopDemand.Row[] rows, string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                EnsureDirectory(path);
                bool needsHeader = !File.Exists(path) || new FileInfo(path).Length == 0;
                File.AppendAllText(path, Build(rows, needsHeader), new UTF8Encoding(false));
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("DemandCsv could not append to " + path + ": " + exception.Message);
                return false;
            }
        }

        /// <summary>Removes a log file. For a fresh run or a test; absent is success.</summary>
        public static bool TryDelete(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("DemandCsv could not delete " + path + ": " + exception.Message);
                return false;
            }
        }

        /// <summary>
        /// A field, quoted only when it has to be. A catalog name with a comma in it would
        /// otherwise shift every column after it, and the part names are content that can
        /// change without anyone thinking about this file.
        /// </summary>
        private static string Field(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            bool needsQuotes = value.IndexOf(',') >= 0 || value.IndexOf('"') >= 0 ||
                               value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0;
            if (!needsQuotes) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string Number(int value) =>
            value.ToString(CultureInfo.InvariantCulture);

        private static void EnsureDirectory(string path)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);
        }
    }
}
