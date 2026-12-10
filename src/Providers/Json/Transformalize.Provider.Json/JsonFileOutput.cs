using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Transformalize.Providers.Json {
   internal static class JsonFileOutput {
      public static async Task WriteAsync(string path, Func<StreamWriter, Task> write, CancellationToken token) {
         token.ThrowIfCancellationRequested();
         var destination = Path.GetFullPath(path);
         var temporary = Path.Combine(Path.GetDirectoryName(destination), Guid.NewGuid().ToString("N") + ".tmp");
         var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous);

         try {
            using (stream)
            using (var writer = new StreamWriter(stream)) {
               await write(writer).ConfigureAwait(false);
               await writer.FlushAsync().ConfigureAwait(false);
            }

            token.ThrowIfCancellationRequested();
            if (File.Exists(destination)) {
               File.Replace(temporary, destination, null);
            } else {
               File.Move(temporary, destination);
            }
         } finally {
            File.Delete(temporary);
         }
      }
   }
}
