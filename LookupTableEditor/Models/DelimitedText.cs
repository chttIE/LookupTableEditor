using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Text;

namespace LookupTableEditor.Models;

public static class DelimitedText
{
    public static string Decode(byte[] bytes, Encoding fallback)
    {
        var utf8 = new UTF8Encoding(false, true);
        bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        if (bom) return utf8.GetString(bytes, 3, bytes.Length - 3);
        try { return utf8.GetString(bytes); }
        catch (DecoderFallbackException) { return fallback.GetString(bytes); }
    }
    public static List<List<string>> Parse(string text, char delimiter)
    {
        var rows = new List<List<string>>(); var row = new List<string>(); var field = new StringBuilder();
        bool quoted = false, closed = false, start = true;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted) { if (c == '\"') { if (i + 1 < text.Length && text[i + 1] == '\"') { field.Append('\"'); i++; } else { quoted = false; closed = true; } } else field.Append(c); continue; }
            if (c == '\"') { if (!start) throw new FormatException("Unexpected quote"); quoted = true; start = false; continue; }
            if (c == delimiter || c == '\r' || c == '\n') { row.Add(field.ToString()); field.Clear(); start = true; closed = false; if (c != delimiter) { rows.Add(row); row = new List<string>(); if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++; } continue; }
            if (closed) throw new FormatException("Unexpected text after quote"); field.Append(c); start = false;
        }
        if (quoted) throw new FormatException("Unclosed quote");
        if (!start || row.Count > 0 || (text.Length > 0 && text[text.Length - 1] == delimiter)) { row.Add(field.ToString()); rows.Add(row); }
        return rows;
    }
    public static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
    public static string Formula(string table, string column, string defaultValue, bool text, IEnumerable<string> keys) =>
        "size_lookup(" + Quote(table) + ", " + Quote(column) + ", " + (text ? Quote(defaultValue) : defaultValue) + ", " + string.Join(", ", keys) + ")";
    public static void Paste(DataTable table, string text, int rowIndex, int columnIndex, char delimiter = '\t')
    {
        var rows = Parse(text, delimiter); var values = new List<object[]>();
        if (rowIndex < 0 || columnIndex < 0 || columnIndex >= table.Columns.Count) throw new ArgumentException("Invalid selection");
        foreach (var row in rows) { if (columnIndex + row.Count > table.Columns.Count) throw new FormatException("Pasted data exceeds table width"); var converted = new object[row.Count]; for (int i = 0; i < row.Count; i++) { var value = row[i]; if (table.Columns[columnIndex + i].DataType == typeof(string)) converted[i] = value; else if (string.IsNullOrWhiteSpace(value)) converted[i] = DBNull.Value; else if (double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out double n) || double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out n) || double.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) { if (double.IsNaN(n) || double.IsInfinity(n)) throw new FormatException("Invalid number: " + value); converted[i] = n; } else throw new FormatException("Invalid number: " + value); } values.Add(converted); }
        while (table.Rows.Count < rowIndex + values.Count) table.Rows.Add(table.NewRow());
        for (int r = 0; r < values.Count; r++) for (int c = 0; c < values[r].Length; c++) table.Rows[rowIndex + r][columnIndex + c] = values[r][c];
    }
}
