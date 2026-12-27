using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;
using Autofac;
using Transformalize.Configuration;
using Transformalize.Containers.Autofac;
using Transformalize.Context;
using Transformalize.Contracts;
using Transformalize.Impl;
using Transformalize.Logging;

namespace StreamingTestSupport;

internal static class Setup {
   public static InputContext Context(string entityAttributes = "", string fields = "<add name='Value'/>") {
      using var scope = new ConfigurationContainer().CreateScope($"<add name='Stream' read-only='true'><connections><add name='input' provider='internal' start='0'/></connections><entities><add name='Rows' {entityAttributes}><fields>{fields}</fields></add></entities></add>", new NullLogger());
      var process = scope.Resolve<Process>();
      return new InputContext(new PipelineContext(new NullLogger(), process, process.Entities[0]));
   }
}
internal sealed class CountingFactory(int capacity) : IRowFactory {
   private readonly RowFactory _inner = new(capacity, false, false);
   public int Created { get; private set; }
   public IRow Create() { Created++; return _inner.Create(); }
   public IRow Clone(IRow row, IEnumerable<IField> fields) => _inner.Clone(row, fields);
}
internal sealed class ObservedStream(byte[] bytes) : Stream {
   private readonly MemoryStream _inner = new(bytes);
   public int BytesRead { get; private set; }
   public bool Disposed { get; private set; }
   public override bool CanSeek => false;
   public override bool CanRead => !Disposed;
   public override bool CanWrite => false;
   public override long Length => bytes.Length;
   public override long Position { get => BytesRead; set => throw new NotSupportedException(); }
   public override int Read(byte[] buffer, int offset, int count) => throw new AssertFailedException("Synchronous I/O selected");
   public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) {
      token.ThrowIfCancellationRequested();
      var read = _inner.Read(buffer, offset, count);
      BytesRead += read;
      return Task.FromResult(read);
   }
   protected override void Dispose(bool disposing) { Disposed = true; if (disposing) _inner.Dispose(); base.Dispose(disposing); }
   public override void Flush() => throw new NotSupportedException();
   public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
   public override void SetLength(long value) => throw new NotSupportedException();
   public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
