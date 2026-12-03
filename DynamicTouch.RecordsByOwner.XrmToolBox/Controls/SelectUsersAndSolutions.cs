using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace DynamicTouch.RecordsByOwner
{
    public partial class SelectUsersAndSolutions : UserControl
    {
        public SelectUsersAndSolutions()
        {
            InitializeComponent();
            textBoxSolutionSearch.TextChanged += (sender, args) => SolutionSearchChanged?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler UserSearchChanged;
        public event EventHandler SolutionSearchChanged;

        public string UserSearchText => textBoxUserSearch.Text;
        public string SolutionSearchText => textBoxSolutionSearch.Text;

        public bool IsUpdatingList { get; private set; }

        public void SetVisibleUsers(IList<User> users)
        {
            IsUpdatingList = true;
            try
            {
                checkedListBoxUsers.DataSource = null;
                checkedListBoxUsers.DataSource = users;
                for (var index = 0; index < users.Count; index++)
                {
                    checkedListBoxUsers.SetItemChecked(index, users[index].IsSelected);
                }
            }
            finally { IsUpdatingList = false; }
        }

        public void SetSolutions(IList<Solution> solutions)
        {
            IsUpdatingList = true;
            try
            {
                checkedListBoxSolutions.DataSource = null;
                checkedListBoxSolutions.DataSource = solutions;
                for (var index = 0; index < solutions.Count; index++)
                {
                    checkedListBoxSolutions.SetItemChecked(index, solutions[index].IsSelected);
                }
            }
            finally { IsUpdatingList = false; }
        }

        private void textBoxUserSearch_TextChanged(object sender, EventArgs e)
        {
            UserSearchChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
