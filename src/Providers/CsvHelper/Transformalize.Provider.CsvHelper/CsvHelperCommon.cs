using CsvHelper;
using System;
using Transformalize.Context;
using Transformalize.Contracts;

namespace Transformalize.Providers.CsvHelper {
   public class CsvHelperWriterBase {

      private readonly OutputContext _context;

      protected CsvWriterOptions Config { get; set; }
      protected string Delimiter { get; }

      public CsvHelperWriterBase(OutputContext context) {
         _context = context;

         Delimiter = string.IsNullOrEmpty(_context.Connection.Delimiter) ? "," : _context.Connection.Delimiter;
         Config = new CsvWriterOptions {
            Separator = Delimiter[0],
            Quote = string.IsNullOrEmpty(_context.Connection.TextQualifier) ? '"' : _context.Connection.TextQualifier[0],
            NewLine = GetNewLine(_context.Connection.LineEnding),
            ShouldQuote = static (value, _, _, _) => value.Length != 0 && (value[0] == ' ' || value[value.Length - 1] == ' ')
         };
      }

      private static string GetNewLine(string lineEnding) {
         switch (lineEnding) {
            case "crlf":
               return "\r\n";
            case "lf":
               return "\n";
            default:
               return Environment.NewLine;
         }
      }
      public void WriteHeader(CsvWriter writer) => WriteHeader(writer.WriteField);

      protected void WriteHeader(Action<string> writeField) {
         foreach (var field in _context.OutputFields) {
            writeField(field.Label == string.Empty ? field.Alias : field.Label);
         }
      }

      public void WriteRow(CsvWriter writer, IRow row) => WriteRow(writer.WriteField, row);

      protected void WriteRow(Action<string> writeField, IRow row) {
         foreach (var field in _context.OutputFields) {

            string strVal;

            switch (field.Type) {
               case "byte[]":
                  strVal = Convert.ToBase64String((byte[])row[field]);
                  break;
               case "string":
                  strVal = row[field] is string str ? str : row[field].ToString();
                  break;
               case "datetime":
                  var format = field.Format == string.Empty ? "o" : field.Format.Replace("AM/PM", "tt");
                  strVal = row[field] is DateTime dt ? dt.ToString(format) : Convert.ToDateTime(row[field]).ToString(format);
                  break;
               case "float":
               case "decimal":
               case "single":
               case "double":
                  if (field.Format == string.Empty) {
                     strVal = row[field].ToString();
                  } else {
                     switch (field.Type) {
                        case "single":
                        case "float":
                           strVal = row[field] is float flt ? flt.ToString(field.Format) : Convert.ToSingle(row[field]).ToString(field.Format);
                           break;
                        case "decimal":
                           strVal = row[field] is decimal dec ? dec.ToString(field.Format) : Convert.ToDecimal(row[field]).ToString(field.Format);
                           break;
                        case "double":
                           strVal = row[field] is double dbl ? dbl.ToString(field.Format) : Convert.ToDouble(row[field]).ToString(field.Format);
                           break;
                        default:
                           strVal = row[field].ToString();
                           break;
                     }
                  }
                  break;
               default:
                  strVal = row[field].ToString();
                  break;
            }
            writeField(strVal);

         }
      }
   }
}
