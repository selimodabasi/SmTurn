using System.ComponentModel;

namespace SmTurn.Core.Models;

[AttributeUsage(AttributeTargets.Property)]
public sealed class AppliesToAttribute : Attribute
{
    public ToolType[] Types { get; }
    public AppliesToAttribute(params ToolType[] types) => Types = types;
}

public sealed class ToolTypeDescriptionProvider : TypeDescriptionProvider
{
    public ToolTypeDescriptionProvider() : base(TypeDescriptor.GetProvider(typeof(object))) { }

    public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object? instance)
        => new ToolTypeDescriptor(base.GetTypeDescriptor(objectType, instance), instance as CuttingTool);

    private sealed class ToolTypeDescriptor : CustomTypeDescriptor
    {
        private readonly CuttingTool? tool;

        public ToolTypeDescriptor(ICustomTypeDescriptor? parent, CuttingTool? tool) : base(parent)
            => this.tool = tool;

        public override PropertyDescriptorCollection GetProperties() => GetProperties(null);

        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes)
        {
            PropertyDescriptorCollection all = base.GetProperties(attributes);
            if (tool is null) return all; // DataGridView bağlaması için tüm alanlar

            PropertyDescriptor[] visible = all.Cast<PropertyDescriptor>()
                .Where(p => p.Attributes[typeof(AppliesToAttribute)] is not AppliesToAttribute a
                         || a.Types.Contains(tool.Type))
                .ToArray();

            return new PropertyDescriptorCollection(visible, true);
        }
    }
}
