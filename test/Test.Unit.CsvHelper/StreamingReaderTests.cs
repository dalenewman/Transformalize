using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StreamingTestSupport;
using Transformalize.Context;
using Transformalize.Contracts;
using Transformalize.Extensions;
using Transformalize.Providers.CsvHelper;

namespace Test.Unit;

[TestClass]
public class StreamingReaderTests {
   [TestMethod]
   [DataRow(false, ",")]
   [DataRow(true, ",")]
   [DataRow(false, "||")]
   [DataRow(true, "||")]
   public async Task FirstRecordArrivesBeforeEofAndOwnedReaderCloses(bool cancel, string delimiter) {
      var context = Setup.Context(fields: "<add name='Value' type='int'/>");
      context.Connection.Delimiter = delimiter;
      var factory = new CountingFactory(context.RowCapacity);
      using var source = new ObservedStream(Encoding.UTF8.GetBytes(string.Join("\n", Enumerable.Range(1, 10000))));
      IRead reader = new CsvHelperStreamReader(context, new StreamReader(source), factory);
      using var cancellation = new CancellationTokenSource();
      await using (var iterator = reader.ReadAsync().GetAsyncEnumerator(cancellation.Token)) {
         Assert.AreEqual(0, source.BytesRead);
         Assert.IsTrue(await iterator.MoveNextAsync());
         Assert.AreEqual(1, iterator.Current[context.InputFields.Single(f => f.Name == "Value")]);
         Assert.AreEqual(1, factory.Created);
         Assert.IsTrue(source.BytesRead < source.Length / 2);
         if (cancel) {
            cancellation.Cancel();
            await Assert.ThrowsAsync<OperationCanceledException>(async () => await iterator.MoveNextAsync());
         }
      }
      Assert.IsTrue(source.Disposed);
   }

   [TestMethod]
   public async Task QuotedMultilineRecordsAndPagingMatchSync() {
      var context = Setup.Context("page='2' size='1'");
      var factory = new CountingFactory(context.RowCapacity);
      const string csv = "first\n\"second, with\nnewline\"\nthird";
      var expected = new CsvHelperStreamReader(context, new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(csv))), factory).Read().Single();
      var actual = (await new CsvHelperStreamReader(context, new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(csv))), factory).ReadAsync().MaterializeAsync()).Single();
      var field = context.InputFields.Single(f => f.Name == "Value");
      Assert.AreEqual(expected[field], actual[field]);
      Assert.AreEqual("second, with\nnewline", actual[field]);
   }

   [TestMethod]
   [DataRow("|", "'", false)]
   [DataRow("|", "'", true)]
   [DataRow("||", "'", false)]
   [DataRow("||", "'", true)]
   [DataRow("→", "§", false)]
   [DataRow("→", "§", true)]
   public async Task CustomDelimiterAndQuoteRoundTrip(string delimiter, string quote, bool asynchronous) {
      var context = Setup.Context(fields: "<add name='Left'/><add name='Right'/>");
      context.Connection.Delimiter = delimiter;
      context.Connection.TextQualifier = quote;
      context.Connection.Start = 1;
      context.Connection.LineEnding = "crlf";
      var output = new OutputContext(context) { Connection = context.Connection };
      var factory = new CountingFactory(context.RowCapacity);
      var left = context.InputFields.Single(f => f.Name == "Left");
      var right = context.InputFields.Single(f => f.Name == "Right");
      var row = factory.Create();
      // The first separator in the data row crosses the reader's input buffer boundary.
      var leftValue = new string('x', 4095 - $"Left{delimiter}Right\r\n".Length);
      var rightValue = $" {delimiter} {quote} \" \u001e\u001f\r\ncafé ";
      row[left] = leftValue;
      row[right] = rightValue;
      var unquoted = factory.Create();
      const string unquotedValue = "literal\"\u001e\u001f";
      unquoted[left] = "next";
      unquoted[right] = unquotedValue;
      var rows = new[] { row, unquoted };

      using var stream = new MemoryStream();
      using (var destination = new StreamWriter(stream, Encoding.Unicode, 1024, leaveOpen: true))
      using (var writer = new CsvHelperStreamWriter(output, destination, ownsStreamWriter: false)) {
         if (asynchronous) {
            await writer.WriteAsync(rows.AsAsyncEnumerable());
         } else {
            writer.Write(rows);
         }
      }
      stream.Position = 0;
      using (var text = new StreamReader(stream, Encoding.UTF8, true, 1024, leaveOpen: true)) {
         var escaped = rightValue.Replace(quote, quote + quote);
         Assert.AreEqual($"Left{delimiter}Right\r\n{leftValue}{delimiter}{quote}{escaped}{quote}\r\nnext{delimiter}{unquotedValue}\r\n", await text.ReadToEndAsync());
      }

      stream.Position = 0;
      var reader = new CsvHelperStreamReader(context, new StreamReader(stream), factory);
      var actual = asynchronous ? (await reader.ReadAsync().MaterializeAsync()).ToArray() : reader.Read().ToArray();
      Assert.HasCount(2, actual);
      Assert.AreEqual(leftValue, actual[0][left]);
      Assert.AreEqual(rightValue, actual[0][right]);
      Assert.AreEqual("next", actual[1][left]);
      Assert.AreEqual(unquotedValue, actual[1][right]);
   }

   [TestMethod]
   public async Task StartingLineUsesEndOfMultilineRecord() {
      var context = Setup.Context();
      context.Connection.Start = 3;
      var factory = new CountingFactory(context.RowCapacity);
      const string csv = "header\r\n\"first line\r\nsecond line\"\r\n";
      var field = context.InputFields.Single(f => f.Name == "Value");
      var sync = new CsvHelperStreamReader(context, new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(csv))), factory);
      var asynchronous = new CsvHelperStreamReader(context, new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(csv))), factory);

      Assert.AreEqual("first line\r\nsecond line", sync.Read().Single()[field]);
      Assert.AreEqual("first line\r\nsecond line", (await asynchronous.ReadAsync().MaterializeAsync()).Single()[field]);
   }
}
