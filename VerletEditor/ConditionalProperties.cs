using System.ComponentModel;

namespace VerletEditor
{
    /// <summary>
    /// Bas för det egenskapsfönstret visar: bara de egenskaper som betyder något för objektet just nu visas, enligt
    /// <see cref="IsShown"/>. En dold egenskap finns kvar i objektet med sitt värde och visas igen när den åter betyder
    /// något, till exempel massan när Pinned stängs av. En egenskap som ändrar vilka andra som visas har
    /// RefreshProperties.All, så att fönstret frågar efter raderna på nytt när den ändras; egenskapsfönstrets Refresh
    /// gör det också, till exempel när ett test startar.
    /// </summary>
    public abstract class ConditionalProperties : ICustomTypeDescriptor
    {
        /// <summary>Om egenskapen med namnet (C#-namnet, t.ex. nameof(Mass)) ska visas just nu.</summary>
        protected abstract bool IsShown(string propertyName);

        public PropertyDescriptorCollection GetProperties(Attribute[]? attributes)
        {
            var all = TypeDescriptor.GetProperties(this, attributes, noCustomTypeDesc: true);
            return new PropertyDescriptorCollection(all.Cast<PropertyDescriptor>().Where(p => IsShown(p.Name)).ToArray(), readOnly: true);
        }

        public PropertyDescriptorCollection GetProperties() => GetProperties(null);

        // Resten som vanligt, utan den här klassens filtrering.
        public AttributeCollection GetAttributes() => TypeDescriptor.GetAttributes(this, noCustomTypeDesc: true);
        public string? GetClassName() => TypeDescriptor.GetClassName(this, noCustomTypeDesc: true);
        public string? GetComponentName() => TypeDescriptor.GetComponentName(this, noCustomTypeDesc: true);
        public TypeConverter? GetConverter() => TypeDescriptor.GetConverter(this, noCustomTypeDesc: true);
        public EventDescriptor? GetDefaultEvent() => TypeDescriptor.GetDefaultEvent(this, noCustomTypeDesc: true);
        public PropertyDescriptor? GetDefaultProperty() => TypeDescriptor.GetDefaultProperty(this, noCustomTypeDesc: true);
        public object? GetEditor(Type editorBaseType) => TypeDescriptor.GetEditor(this, editorBaseType, noCustomTypeDesc: true);
        public EventDescriptorCollection GetEvents() => TypeDescriptor.GetEvents(this, noCustomTypeDesc: true);
        public EventDescriptorCollection GetEvents(Attribute[]? attributes) => TypeDescriptor.GetEvents(this, attributes, noCustomTypeDesc: true);
        public object? GetPropertyOwner(PropertyDescriptor? pd) => this;
    }
}
