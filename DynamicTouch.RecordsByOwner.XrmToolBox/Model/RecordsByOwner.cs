namespace DynamicTouch.RecordsByOwner
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Linq;
    using System.Text;

    public class RecordsByOwner  
    {

        public RecordsByOwner()
        {
            Records = new List<RecordByOwner>();
        }

        public CountStatus Status
        {
            get
            {
                var selectedOwners = Records.Where(owner => owner.IsSelected).ToList();
                if (selectedOwners.Any(owner => owner.Status == CountStatus.Error)) return CountStatus.Error;
                if (selectedOwners.Any(owner => owner.Status == CountStatus.Counting)) return CountStatus.Counting;
                if (selectedOwners.Any(owner => owner.Status == CountStatus.Queued)) return CountStatus.Queued;
                if (selectedOwners.Count > 0 && selectedOwners.All(owner => owner.Status == CountStatus.Ready))
                    return CountStatus.Ready;
                return CountStatus.None;
            }
        }

        public int Count { get { return Records.Sum(s => s.Count);  } }
        public List<RecordByOwner> Records { get; set; }


        public override string ToString()
        {
            StringBuilder builder = new StringBuilder();
            Records.Where(R=>R.IsSelected).ToList().ForEach(s =>
                {
                    builder.Append($"{s.UserName}: {s.Count}\n");
                }
            );
            return builder.ToString();
        }

    }
}
