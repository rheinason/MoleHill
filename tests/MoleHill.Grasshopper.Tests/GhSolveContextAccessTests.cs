// GhSolveContext reads each input with the access that input actually has.
using System.Reflection;
using Grasshopper.Kernel;
using MoleHill.Grasshopper.Components;
using MoleHill.Grasshopper.Registry;
using Xunit;

namespace MoleHill.Grasshopper.Tests;

public class GhSolveContextAccessTests
{
    [Fact]
    public void GetNumbers_ItemInput_ReturnsTheItem()
    {
        // Grade Path's Max Edge Distance is an item input that its solve reads as a list.
        var component = new GradePathComponent();
        int index = component.Params.Input.FindIndex(p => p.Name == "Max Edge Distance");
        Assert.Equal(GH_ParamAccess.item, component.Params.Input[index].Access);

        var context = Context(component, new Dictionary<int, object[]> { [index] = [2.5] });

        Assert.Equal([2.5], context.GetNumbers(index));
    }

    [Fact]
    public void GetText_ListInput_ReturnsTheFirstItem()
    {
        // Mesh Simplify's Mode is a list input that its solve reads as one value.
        var component = new MeshSimplifyComponent();
        int index = component.Params.Input.FindIndex(p => p.Name == "Mode");
        Assert.Equal(GH_ParamAccess.list, component.Params.Input[index].Access);

        var context = Context(component, new Dictionary<int, object[]> { [index] = ["Target vertex count", "ignored"] });

        Assert.Equal("Target vertex count", context.GetText(index, "Maximum deviation"));
    }

    [Fact]
    public void Readers_UnsetInputs_ReturnFallbacks()
    {
        var component = new GradePathComponent();
        var context = Context(component, new Dictionary<int, object[]>());
        int maxEdge = component.Params.Input.FindIndex(p => p.Name == "Max Edge Distance");
        int widths = component.Params.Input.FindIndex(p => p.Name == "Width");

        Assert.Empty(context.GetNumbers(maxEdge));
        Assert.Empty(context.GetNumbers(widths));
        Assert.Equal(7.0, context.GetNumber(widths, 7.0));
    }

    private static GhSolveContext Context(GH_Component component, Dictionary<int, object[]> data)
    {
        IGH_DataAccess access = DispatchProxy.Create<IGH_DataAccess, StrictDataAccess>();
        var strict = (StrictDataAccess)(object)access;
        strict.Component = component;
        strict.Data = data;
        return new GhSolveContext(component, access);
    }

    /// <summary>Serves data per input index and throws, as Grasshopper does, when a read's kind does not
    /// match the input's access.</summary>
    public class StrictDataAccess : DispatchProxy
    {
        public GH_Component Component { get; set; } = null!;

        public Dictionary<int, object[]> Data { get; set; } = new();

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            int index = (int)args![0]!;
            GH_ParamAccess access = Component.Params.Input[index].Access;
            Data.TryGetValue(index, out object[]? values);
            switch (method!.Name)
            {
                case "GetData":
                    if (access != GH_ParamAccess.item)
                        throw new InvalidOperationException("GetData() can only be called on a parameter with access set to GH_ParamAccess.item");
                    if (values is not { Length: > 0 })
                        return false;
                    args[1] = values[0];
                    return true;
                case "GetDataList":
                    if (access != GH_ParamAccess.list)
                        throw new InvalidOperationException("GetDataList() can only be called on a parameter with access set to GH_ParamAccess.list");
                    if (values is not { Length: > 0 })
                        return false;
                    var list = (System.Collections.IList)args[1]!;
                    foreach (object value in values)
                        list.Add(value);
                    return true;
                default:
                    throw new NotSupportedException(method.Name);
            }
        }
    }
}
