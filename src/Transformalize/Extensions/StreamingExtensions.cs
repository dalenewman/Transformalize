using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Transformalize.Contracts;

namespace Transformalize.Extensions {
   /// <summary>Helpers for consuming or creating asynchronous row sequences.</summary>
   public static class StreamingExtensions {
      public static async IAsyncEnumerable<IReadOnlyList<IRow>> PartitionAsync(this IAsyncEnumerable<IRow> rows,
         int size, [EnumeratorCancellation] CancellationToken token = default) {
         if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
         token.ThrowIfCancellationRequested();
         var batch = new List<IRow>(size);
         await foreach (var row in rows.WithCancellation(token).ConfigureAwait(false)) {
            token.ThrowIfCancellationRequested();
            batch.Add(row);
            if (batch.Count == size) {
               yield return batch;
               batch = new List<IRow>(size);
            }
         }
         token.ThrowIfCancellationRequested();
         if (batch.Count != 0) yield return batch;
      }

      public static async Task<List<IRow>> MaterializeAsync(this IAsyncEnumerable<IRow> rows, CancellationToken token = default) {
         token.ThrowIfCancellationRequested();
         var result = new List<IRow>();
         await foreach (var row in rows.WithCancellation(token).ConfigureAwait(false)) {
            token.ThrowIfCancellationRequested();
            result.Add(row);
         }
         return result;
      }

      public static async IAsyncEnumerable<IRow> AsAsyncEnumerable(this IEnumerable<IRow> rows,
         [EnumeratorCancellation] CancellationToken token = default) {
         token.ThrowIfCancellationRequested();
         foreach (var row in rows) {
            token.ThrowIfCancellationRequested();
            yield return row;
         }
         await Task.CompletedTask.ConfigureAwait(false);
      }
   }
}
