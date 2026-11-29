using System;

namespace Json5
{
    /// <summary>
    /// Controls how a field or property is mapped by <see cref="Json5Serializer"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public sealed class Json5PropertyAttribute : Attribute
    {
        public Json5PropertyAttribute() { }

        public Json5PropertyAttribute(string name)
        {
            this.Name = name;
        }

        /// <summary>
        /// Gets or sets the JSON5 property name to map to. When <c>null</c>, the member name is used.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether this member is ignored during mapping.
        /// </summary>
        public bool Ignore { get; set; }
    }
}
