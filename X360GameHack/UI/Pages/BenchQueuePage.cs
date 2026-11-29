using System;
using System.Linq;
using System.Windows.Forms;
using X360GameHack.Core.Services;

namespace X360GameHack.UI.Pages
{
    public sealed class BenchQueuePage:BenchPage
    {
        public override string Title=>"Conversion queue";
        public override string Subtitle=>"One job at a time; jobs survive restarts. Interrupted jobs are not automatically retried.";
        private readonly ListView list=ListStyle.Create(("Operation",280),("Engine",125),("Status",115));
        private readonly TextBlock state=new TextBlock("",Theme.Small,Theme.TextDim);
        public BenchQueuePage()
        {
            var c=AddCard("Queued jobs","Start explicitly. Pause stops before the next job, not mid-conversion. Keep ConsoleBench open while working.");
            c.Add(state);list.Height=Theme.S(320);list.MultiSelect=false;c.Add(list);
            Buttons(c,Btn("Start / resume",Glyph.Play,async()=>{try{await BenchQueue.Start();}catch(Exception e){Report(e.Message);}}),Btn("Pause after current",Glyph.Cancel,BenchQueue.Pause),
                Btn("Remove selected",Glyph.Delete,()=>{if(list.SelectedItems.Count>0)try{BenchQueue.Remove(((BenchQueue.Job)list.SelectedItems[0].Tag).Id);}catch(Exception e){Report(e.Message);}}),
                Btn("Clear finished",Glyph.Clear,()=>{if(Dlg.Confirm("Clear queue history","Clear finished, failed and interrupted records? Files are not removed.","Clear"))try{BenchQueue.ClearFinished();}catch(Exception e){Report(e.Message);}}));
            ResultCard("Selected job details");list.SelectedIndexChanged+=(s,e)=>Details();BenchQueue.Changed+=Refresh;Disposed+=(s,e)=>BenchQueue.Changed-=Refresh;Refresh();
        }
        public override void OnActivated()=>Refresh();
        private void Refresh()
        {
            if(IsDisposed)return;var selected=list.SelectedItems.Count==0?null:((BenchQueue.Job)list.SelectedItems[0].Tag).Id;
            list.BeginUpdate();try{list.Items.Clear();foreach(var j in BenchQueue.Jobs){var row=new ListViewItem(j.Label??"Job"){Tag=j};row.SubItems.Add(j.Tool);row.SubItems.Add(j.State);list.Items.Add(row);if(j.Id==selected)row.Selected=true;}}finally{list.EndUpdate();}
            state.Text=(BenchQueue.Running?(BenchQueue.Paused?"Pausing":"Running"):"Stopped")+" | "+BenchQueue.Jobs.Count(j=>j.State=="Queued")+" waiting";
            if(BenchQueue.LoadError.Length>0)Report(BenchQueue.LoadError);else Details();
        }
        private void Details(){if(list.SelectedItems.Count>0){var j=(BenchQueue.Job)list.SelectedItems[0].Tag;Report(j.Label+"\r\n"+j.State+"\r\n"+j.Expected+"\r\n"+j.Result);}}
    }
}
