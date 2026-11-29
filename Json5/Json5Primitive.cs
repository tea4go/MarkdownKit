using System;

namespace Json5
{
    public abstract class Json5Primitive : Json5Value
    {
        protected abstract object Value { get; }

        public override int GetHashCode()
        {
            return this.Value == null ? 0 : this.Value.GetHashCode();
        }

        public override bool Equals(object obj)
        {
            Json5Primitive o = obj as Json5Primitive;
            if ((object)o == null)
                return false;

            return this.Type == o.Type && object.Equals(this.Value, o.Value);
        }

        public static bool operator ==(Json5Primitive a, Json5Primitive b)
        {
            if (ReferenceEquals(a, b))
                return true;
            if ((object)a == null || (object)b == null)
                return false;

            return a.Equals(b);
        }

        public static bool operator !=(Json5Primitive a, Json5Primitive b)
        {
            return !(a == b);
        }
    }
}
