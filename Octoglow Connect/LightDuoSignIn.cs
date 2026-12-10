using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace OctoglowSender;

internal static class LightDuoSignIn
{
    private static string L(string ro,string en)=>AppStrings.IsEnglish?en:ro;
    internal static async Task<bool> ShowAsync(DeviceDescriptor device,XamlRoot root)
    {
        bool configured=true;try{configured=(await LightDuoDeviceApi.AuthStateAsync(device)).Configured;}catch{}
        var saved=LightDuoSettings.Find(device.Id);var user=new TextBox{Header=AppStrings.Get("connection.user"),Text=saved?.User??"",MaxLength=32};var password=new PasswordBox{Header=AppStrings.Get("connection.password"),MaxLength=64};var problem=new InfoBar{IsOpen=false,IsClosable=false,Severity=InfoBarSeverity.Error};
        var body=new StackPanel{Width=340,Spacing=12,Children={new TextBlock{Text=$"Octoglow Light Duo · {device.Address}:{device.Port}",FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap},new TextBlock{Text=configured?L("Light Duo este în rețea. Introdu contul lui pentru notificări, media și telemetrie.","Light Duo is on the network. Enter its account to send notifications, media and telemetry."):L("Creează contul Light Duo pentru configurarea inițială.","Create the Light Duo account for initial setup."),TextWrapping=TextWrapping.Wrap},user,password,problem}};
        bool signedIn=false;var dialog=new ContentDialog{XamlRoot=root,Title=DialogHeading.Create("\uE72E",configured?L("Autentificare pe Octoglow Light Duo","Sign in to Octoglow Light Duo"):L("Configurează Octoglow Light Duo","Set up Octoglow Light Duo")),Content=body,PrimaryButtonText=AppStrings.Get("clock.signInAction"),CloseButtonText=AppStrings.Get("hub.cancel"),DefaultButton=ContentDialogButton.Primary,RequestedTheme=(root.Content as FrameworkElement)?.ActualTheme??ElementTheme.Default};
        dialog.PrimaryButtonClick+=async(_,args)=>{args.Cancel=true;var wait=args.GetDeferral();try{if(string.IsNullOrWhiteSpace(user.Text)||password.Password.Length<4)throw new InvalidOperationException(L("Completează utilizatorul și parola (minimum 4 caractere).","Enter a username and password (at least 4 characters)."));dialog.IsPrimaryButtonEnabled=false;await LightDuoDeviceApi.SignInAsync(device,user.Text.Trim(),password.Password,!configured,CancellationToken.None);App.DeviceHub.RememberLightDuo(device);signedIn=true;args.Cancel=false;}catch(Exception error){problem.Message=error.Message;problem.IsOpen=true;}finally{dialog.IsPrimaryButtonEnabled=true;wait.Complete();}};
        try{await dialog.ShowAsync();}finally{password.Password="";}return signedIn;
    }
}
