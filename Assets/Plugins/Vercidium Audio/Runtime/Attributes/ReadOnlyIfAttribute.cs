using System;
using UnityEngine;

namespace VAudioUnity
{
    [AttributeUsage(AttributeTargets.Field)]
    public class ReadOnlyIfAttribute : PropertyAttribute
    {
        public ReadOnlyIfAttribute(string fieldName, object mustEqual, bool isInverse = false)
        {
            FieldName = fieldName;
            MustEqual = mustEqual;
            IsInverse = isInverse;
        }

        public string FieldName { get; }
        public object MustEqual { get; }
        public bool IsInverse { get; }
    }
}