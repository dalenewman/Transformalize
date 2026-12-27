using Autofac;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Transformalize;
using Transformalize.Configuration;
using Transformalize.Containers.Autofac;
using Transformalize.Contracts;
using Transformalize.Logging;
using Transformalize.Transforms;

namespace Tests;

[TestClass]
public class TransformChainTypes {
   [TestMethod]
   [DataRow(false)]
   [DataRow(true)]
   public async Task ScalarTransformsUseTheIntermediateValueType(bool streaming) {
      const string xml = """
         <add name='Test'>
           <entities><add name='Rows'>
             <rows><add Number='12' Date='20261009'/></rows>
             <fields>
               <add name='Number' type='int' t='convert(decimal).add(10).convert()'/>
               <add name='Date' t='convert(datetime,yyyyMMdd).tostring(yyyy-MM-dd)'/>
             </fields>
             <calculated-fields>
               <add name='Text' t='copy(Number).convert(decimal).add(11).replace(3,9)'/>
               <add name='Boxed' type='object' t='copy(Number).convert(decimal)'/>
             </calculated-fields>
           </add></entities>
         </add>
         """;

      var entity = await Execute(xml, streaming);
      var row = entity.Rows.Single();
      Assert.AreEqual("int", entity.GetField("Number").Type);
      Assert.AreEqual(22, row["Number"]);
      Assert.AreEqual("2026-10-09", row["Date"]);
      Assert.AreEqual("99", row["Text"]);
      Assert.AreEqual(22m, row["Boxed"]);
   }

   [TestMethod]
   [DataRow(false)]
   [DataRow(true)]
   public async Task PassThroughStepsPreserveTheTypeForTheNextTransformAndTheOutput(bool streaming) {
      const string xml = """
         <add name='Test'>
           <entities><add name='Rows'>
             <rows><add Number='12'/><add Number='30'/></rows>
             <fields>
               <add name='Number' type='int' t='tostring().log()'/>
             </fields>
             <calculated-fields>
               <add name='Text' t='copy(Number).convert(decimal).include(12).log().add(10).log()'/>
             </calculated-fields>
           </add></entities>
         </add>
         """;

      var entity = await Execute(xml, streaming);
      var row = entity.Rows.Single();
      Assert.AreEqual(12, row["Number"]);
      Assert.AreEqual("22", row["Text"]);
   }

   [TestMethod]
   [DataRow(false)]
   [DataRow(true)]
   public async Task ArraysStayAvailableThroughLogging(bool streaming) {
      const string xml = """
         <add name='Test'>
           <entities><add name='Rows'>
             <rows><add Text='z|a|b'/></rows>
             <fields><add name='Text'/></fields>
             <calculated-fields>
               <add name='Second' t='copy(Text).split(|).log().sort().log().get(1)'/>
               <add name='Joined' t='copy(Text).split(|).log().join(-)'/>
               <add name='Parts' t='copy(Text).split(|).log()'/>
             </calculated-fields>
           </add></entities>
         </add>
         """;

      var entity = await Execute(xml, streaming);
      var row = entity.Rows.Single();
      Assert.AreEqual("b", row["Second"]);
      Assert.AreEqual("z-a-b", row["Joined"]);
      CollectionAssert.AreEqual(new[] { "z", "a", "b" }, (string[])row["Parts"]);
   }

   [TestMethod]
   [DataRow(false)]
   [DataRow(true)]
   public async Task NamedInputsKeepTheirOwnTypes(bool streaming) {
      const string xml = """
         <add name='Test'>
           <entities><add name='Rows'>
             <rows><add Number='12' Other='-7' Text='hello'/></rows>
             <fields><add name='Number'/><add name='Other' type='int'/><add name='Text'/></fields>
             <calculated-fields>
               <add name='Total' type='int' t='copy(Number).convert(decimal).copy(Total,Other).add()'/>
               <add name='Magnitude' type='int'>
                 <transforms>
                   <add method='convert' type='decimal'><parameters><add field='Number'/></parameters></add>
                   <add method='abs'><parameters><add field='Other'/></parameters></add>
                 </transforms>
               </add>
               <add name='TextCopy' t='copy(Text).tostring()'/>
             </calculated-fields>
           </add></entities>
         </add>
         """;

      var entity = await Execute(xml, streaming);
      var row = entity.Rows.Single();
      Assert.AreEqual(5, row["Total"]);
      Assert.AreEqual(7, row["Magnitude"]);
      Assert.AreEqual("hello", row["TextCopy"]);
   }

   [TestMethod]
   [DataRow(false)]
   [DataRow(true)]
   public async Task AnUnknownResultUsesTheDeclaredTypeForTheNextTransform(bool streaming) {
      const string xml = """
         <add name='Test'>
           <entities><add name='Rows'>
             <rows><add Number='-12'/></rows>
             <fields><add name='Number' type='int' t='tostring().unknownresult().log().abs()'/></fields>
           </add></entities>
         </add>
         """;
      var transform = new TransformHolder(context => new UnknownResultTransform(context),
         new[] { new OperationSignature("unknownresult") });

      var entity = await Execute(xml, streaming, transform);
      Assert.AreEqual(12, entity.Rows.Single()["Number"]);
   }

   private static async Task<Entity> Execute(string xml, bool streaming, params TransformHolder[] transforms) {
      var logger = new MemoryLogger(LogLevel.Info);
      using var config = new ConfigurationContainer(transforms).CreateScope(xml, logger);
      var process = config.Resolve<Process>();
      using var scope = new Container(transforms).CreateScope(process, logger);
      var controller = scope.Resolve<IProcessController>();
      if (streaming) {
         await controller.ExecuteAsync();
      } else {
         controller.Execute();
      }

      var errors = logger.Log.Where(entry => entry.Level == "Error").Select(entry => entry.Message);
      Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
      return process.Entities.Single();
   }

   private sealed class UnknownResultTransform(IContext context) : BaseTransform(context, null) {
      public override IRow Operate(IRow row) {
         row[Context.Field] = int.Parse((string)row[Context.Field]);
         return row;
      }
   }
}
