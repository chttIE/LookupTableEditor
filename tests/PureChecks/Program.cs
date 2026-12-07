using System.Data;
using LookupTableEditor.Models;

static void Check(bool value) { if (!value) throw new Exception("Check failed"); }
System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
var legacyEncoding = System.Text.Encoding.GetEncoding(1251);
const string cyrillic = "Таблица,Диаметр";
var utf8 = System.Text.Encoding.UTF8.GetBytes(cyrillic);
Check(DelimitedText.Decode(utf8, legacyEncoding) == cyrillic);
Check(DelimitedText.Decode(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(utf8).ToArray(), legacyEncoding) == cyrillic);
Check(DelimitedText.Decode(legacyEncoding.GetBytes(cyrillic), legacyEncoding) == cyrillic);
var parsed = DelimitedText.Parse("\"a,b\",\"c\"\"d\"\r\n\"multi\nline\",x\r\n", ',');
Check(parsed.Count == 2 && parsed[0][0] == "a,b" && parsed[0][1] == "c\"d" && parsed[1][0] == "multi\nline");
var table = new DataTable(); table.Columns.Add("text", typeof(string)); table.Columns.Add("number", typeof(double));
DelimitedText.Paste(table, "\"hello\tworld\"\t1,5", 0, 0);
Check(table.Rows.Count == 1 && (string)table.Rows[0][0] == "hello\tworld" && (double)table.Rows[0][1] == 1.5);
try { DelimitedText.Paste(table, "changed\tbad\nnew\t2", 0, 0); throw new Exception("Bad numeric value accepted"); } catch (FormatException) { }
Check(table.Rows.Count == 1 && (string)table.Rows[0][0] == "hello\tworld");
foreach (var value in new[] { "NaN", "Infinity", "-Infinity", "1e999" })
{
    try { DelimitedText.Paste(table, "changed\t" + value, 0, 0); throw new Exception("Non-finite number accepted: " + value); } catch (FormatException) { }
    Check(table.Rows.Count == 1 && (string)table.Rows[0][0] == "hello\tworld" && (double)table.Rows[0][1] == 1.5);
}
try { DelimitedText.Paste(table, "a\tb\tc", 0, 0); throw new Exception("Overflow accepted"); } catch (FormatException) { }
Check(DelimitedText.Formula("table", "result", "0 mm", false, new[] { "key" }) == "size_lookup(\"table\", \"result\", 0 mm, key)");
Check(DelimitedText.Formula("table", "result", "a\"b", true, new[] { "key" }).Contains("\"a\"\"b\""));
Console.WriteLine("Pure checks passed");
