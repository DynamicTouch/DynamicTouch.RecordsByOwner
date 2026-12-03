namespace DynamicTouch.RecordsByOwner
{
    using System;

    public class Solution
    {
        public Guid Id { get; set; }

        public string Name { get; set; }

        public string UniqueName { get; set; }

        public bool IsActive { get; set; }

        public bool IsSelected { get; set; }

        public override string ToString()
        {
            return Name;
        }
    }
}
