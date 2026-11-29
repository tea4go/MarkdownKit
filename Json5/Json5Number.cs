using System.Globalization;

namespace Json5
{
    public class Json5Number : Json5Primitive
    {
        private readonly double value;
        private readonly string raw;

        public Json5Number(double value)
        {
            this.value = value;
        }

        internal Json5Number(string raw, double value)
        {
            this.raw = raw;
            this.value = value;
        }

        public override Json5Type Type
        {
            get { return Json5Type.Number; }
        }

        protected override object Value
        {
            get { return this.value; }
        }

        /// <summary>
        /// Gets the original text of the number as it appeared in the parsed input, if any.
        /// Used to preserve the exact representation (for example <c>0x10</c>, <c>+2</c> or <c>-0</c>).
        /// </summary>
        internal string Raw
        {
            get { return this.raw; }
        }

        internal override string ToJson5String(string space, string indent, bool useOneSpaceIndent = false)
        {
            string text = this.raw ?? this.value.ToString(CultureInfo.InvariantCulture);
            return AddIndent(text, indent, useOneSpaceIndent);
        }

        public static implicit operator double(Json5Number value)
        {
            return value.value;
        }
    }
}
