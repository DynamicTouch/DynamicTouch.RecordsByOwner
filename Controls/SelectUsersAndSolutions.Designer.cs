namespace DynamicTouch.RecordsByOwner
{
    partial class SelectUsersAndSolutions
    {
        private System.ComponentModel.IContainer components = null;
        private System.Windows.Forms.SplitContainer splitContainer1;
        private System.Windows.Forms.CheckedListBox checkedListBoxUsers;
        private System.Windows.Forms.CheckedListBox checkedListBoxSolutions;
        private System.Windows.Forms.TextBox textBoxUserSearch;
        private System.Windows.Forms.Label labelUsers;
        private System.Windows.Forms.Label labelSolutions;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null)) components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.splitContainer1 = new System.Windows.Forms.SplitContainer();
            this.checkedListBoxUsers = new System.Windows.Forms.CheckedListBox();
            this.checkedListBoxSolutions = new System.Windows.Forms.CheckedListBox();
            this.textBoxUserSearch = new System.Windows.Forms.TextBox();
            this.labelUsers = new System.Windows.Forms.Label();
            this.labelSolutions = new System.Windows.Forms.Label();
            ((System.ComponentModel.ISupportInitialize)(this.splitContainer1)).BeginInit();
            this.splitContainer1.Panel1.SuspendLayout();
            this.splitContainer1.Panel2.SuspendLayout();
            this.splitContainer1.SuspendLayout();
            this.SuspendLayout();
            //
            // splitContainer1
            //
            this.splitContainer1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.splitContainer1.Location = new System.Drawing.Point(0, 0);
            this.splitContainer1.Name = "splitContainer1";
            this.splitContainer1.Orientation = System.Windows.Forms.Orientation.Horizontal;
            this.splitContainer1.Panel1.Controls.Add(this.checkedListBoxUsers);
            this.splitContainer1.Panel1.Controls.Add(this.textBoxUserSearch);
            this.splitContainer1.Panel1.Controls.Add(this.labelUsers);
            this.splitContainer1.Panel1MinSize = 100;
            this.splitContainer1.Panel2.Controls.Add(this.checkedListBoxSolutions);
            this.splitContainer1.Panel2.Controls.Add(this.labelSolutions);
            this.splitContainer1.Panel2MinSize = 100;
            this.splitContainer1.Size = new System.Drawing.Size(502, 393);
            this.splitContainer1.SplitterDistance = 205;
            this.splitContainer1.TabIndex = 0;
            //
            // checkedListBoxUsers
            //
            this.checkedListBoxUsers.Dock = System.Windows.Forms.DockStyle.Fill;
            this.checkedListBoxUsers.FormattingEnabled = true;
            this.checkedListBoxUsers.Location = new System.Drawing.Point(0, 51);
            this.checkedListBoxUsers.Name = "checkedListBoxUsers";
            this.checkedListBoxUsers.Size = new System.Drawing.Size(502, 154);
            this.checkedListBoxUsers.TabIndex = 2;
            //
            // textBoxUserSearch
            //
            this.textBoxUserSearch.Dock = System.Windows.Forms.DockStyle.Top;
            this.textBoxUserSearch.Location = new System.Drawing.Point(0, 23);
            this.textBoxUserSearch.Name = "textBoxUserSearch";
            this.textBoxUserSearch.Size = new System.Drawing.Size(502, 28);
            this.textBoxUserSearch.TabIndex = 1;
            this.textBoxUserSearch.TextChanged += new System.EventHandler(this.textBoxUserSearch_TextChanged);
            //
            // labelUsers
            //
            this.labelUsers.Dock = System.Windows.Forms.DockStyle.Top;
            this.labelUsers.Location = new System.Drawing.Point(0, 0);
            this.labelUsers.Name = "labelUsers";
            this.labelUsers.Size = new System.Drawing.Size(502, 23);
            this.labelUsers.TabIndex = 0;
            this.labelUsers.Text = "Users (search by name or email)";
            this.labelUsers.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // checkedListBoxSolutions
            //
            this.checkedListBoxSolutions.Dock = System.Windows.Forms.DockStyle.Fill;
            this.checkedListBoxSolutions.FormattingEnabled = true;
            this.checkedListBoxSolutions.Location = new System.Drawing.Point(0, 23);
            this.checkedListBoxSolutions.Name = "checkedListBoxSolutions";
            this.checkedListBoxSolutions.Size = new System.Drawing.Size(502, 165);
            this.checkedListBoxSolutions.TabIndex = 1;
            this.checkedListBoxSolutions.ItemCheck += new System.Windows.Forms.ItemCheckEventHandler(this.checkedListBoxSolutions_ItemCheck);
            //
            // labelSolutions
            //
            this.labelSolutions.Dock = System.Windows.Forms.DockStyle.Top;
            this.labelSolutions.Location = new System.Drawing.Point(0, 0);
            this.labelSolutions.Name = "labelSolutions";
            this.labelSolutions.Size = new System.Drawing.Size(502, 23);
            this.labelSolutions.TabIndex = 0;
            this.labelSolutions.Text = "Solutions";
            this.labelSolutions.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // SelectUsersAndSolutions
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(8F, 16F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.splitContainer1);
            this.Name = "SelectUsersAndSolutions";
            this.Size = new System.Drawing.Size(502, 393);
            this.splitContainer1.Panel1.ResumeLayout(false);
            this.splitContainer1.Panel1.PerformLayout();
            this.splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.splitContainer1)).EndInit();
            this.splitContainer1.ResumeLayout(false);
            this.ResumeLayout(false);
        }
    }
}
