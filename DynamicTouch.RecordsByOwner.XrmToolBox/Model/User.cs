namespace DynamicTouch.RecordsByOwner
{
    using System;

    public class User
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public bool IsSelected { get; set; }

        public override string ToString()
        {
            return string.IsNullOrWhiteSpace(Email) ? Name : $"{Name} ({Email})";
        }
    }
}
