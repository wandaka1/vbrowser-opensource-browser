namespace VBrowser.Services;
internal static class BrowserWork
{
    internal sealed record Item(string Id,string Title,string Detail,double? Progress,bool Done,Action? Cancel,DateTime Updated);
    static readonly Dictionary<string,Item> items=[];
    static DateTime notified;
    internal static event Action? Changed;
    internal static Item[] All {get{lock(items)return items.Values.OrderByDescending(x=>x.Updated).ToArray();}}
    internal static void Report(string id,string title,string detail,double? progress=null,bool done=false,Action? cancel=null)
    {
        lock(items){items[id]=new(id,title,detail,progress,done,done?null:cancel,DateTime.UtcNow);while(items.Count>50){var old=items.Values.Where(x=>x.Done).MinBy(x=>x.Updated);if(old is null)break;items.Remove(old.Id);}}
        if(done||DateTime.UtcNow-notified>TimeSpan.FromMilliseconds(150)){notified=DateTime.UtcNow;MainThread.BeginInvokeOnMainThread(()=>Changed?.Invoke());}
    }
    internal static void ClearCompleted(){lock(items){foreach(var id in items.Values.Where(x=>x.Done).Select(x=>x.Id).ToArray())items.Remove(id);}Changed?.Invoke();}
    internal static async Task Show(Page page)
    {
        var panel=new BrowserPanel("Activity");
        var rows=new Dictionary<string,(View Row,Label Title,Label Detail,ProgressBar Bar,ActivityIndicator Spinner,Button Cancel)>();
        var empty=new Label{Text="No recent activity."};panel.Body.Children.Add(empty);
        void Refresh(){
            var latest=All;empty.IsVisible=latest.Length==0;
            foreach(var id in rows.Keys.Where(id=>!latest.Any(item=>item.Id==id)).ToArray()){panel.Body.Children.Remove(rows[id].Row);rows.Remove(id);}
            foreach(var item in latest){
                if(!rows.TryGetValue(item.Id,out var controls)){
                    var row=new VerticalStackLayout{Spacing=4,Padding=8};var title=new Label{FontAttributes=FontAttributes.Bold,FontSize=13};var detail=new Label{FontSize=12};var bar=new ProgressBar();var spinner=new ActivityIndicator{HeightRequest=18,HorizontalOptions=LayoutOptions.Start};var cancel=new Button{Text="Cancel",HeightRequest=40};var id=item.Id;cancel.Clicked+=(_,_)=>All.FirstOrDefault(x=>x.Id==id)?.Cancel?.Invoke();
                    row.Children.Add(title);row.Children.Add(detail);row.Children.Add(bar);row.Children.Add(spinner);row.Children.Add(cancel);controls=(row,title,detail,bar,spinner,cancel);rows[id]=controls;panel.Body.Children.Add(row);
                }
                controls.Title.Text=item.Title;controls.Detail.Text=item.Detail;controls.Bar.IsVisible=!item.Done&&item.Progress.HasValue;controls.Bar.Progress=item.Progress??0;controls.Spinner.IsVisible=!item.Done&&!item.Progress.HasValue;controls.Spinner.IsRunning=controls.Spinner.IsVisible;controls.Cancel.IsVisible=!item.Done&&item.Cancel is not null;
            }
        }
        panel.Appearing+=(_,_)=>Changed+=Refresh;panel.Disappearing+=(_,_)=>Changed-=Refresh;Refresh();await page.Navigation.PushModalAsync(panel,false);
    }
}
internal sealed class WorkStatusView:ContentView
{
    readonly Label label=new(){FontSize=12,MaxLines=1,LineBreakMode=LineBreakMode.TailTruncation};
    readonly ProgressBar progress=new();
    readonly ActivityIndicator spinner=new(){HeightRequest=16,WidthRequest=16};
    internal WorkStatusView(Page page)
    {
        IsVisible=false;MaximumWidthRequest=480;HorizontalOptions=LayoutOptions.Center;VerticalOptions=LayoutOptions.End;Margin=new Thickness(12,12,12,56);ZIndex=30;
        var more=new Button{Text="Activity",HeightRequest=36,FontSize=12,Padding=new Thickness(8,0)};more.Clicked+=async(_,_)=>await BrowserWork.Show(page);
        var top=new Grid{ColumnSpacing=8,ColumnDefinitions=new ColumnDefinitionCollection(new(GridLength.Auto),new(GridLength.Star),new(GridLength.Auto))};top.Add(spinner,0);top.Add(label,1);top.Add(more,2);
        var body=new VerticalStackLayout{Spacing=4,Children={top,progress}};var card=new Border{Content=body,Padding=10,StrokeThickness=.5,StrokeShape=new Microsoft.Maui.Controls.Shapes.RoundRectangle{CornerRadius=8}};card.SetDynamicResource(BackgroundColorProperty,"DialogBackground");card.SetDynamicResource(Border.StrokeProperty,"ChromeBorderBrush");Content=card;
        Loaded+=(_,_)=>{BrowserWork.Changed+=Refresh;Refresh();};Unloaded+=(_,_)=>BrowserWork.Changed-=Refresh;
    }
    void Refresh(){var item=BrowserWork.All.FirstOrDefault(x=>!x.Done);IsVisible=item is not null;if(item is null)return;label.Text=item.Title+" · "+item.Detail;progress.IsVisible=item.Progress.HasValue;progress.Progress=item.Progress??0;spinner.IsVisible=!item.Progress.HasValue;spinner.IsRunning=spinner.IsVisible;}
}
