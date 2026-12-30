using System.Text;
using Microsoft.Extensions.Logging;
using ZhiYu.Services;

namespace ZhiYu;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		// 支持 GB18030/GBK 等中文文本编码（TXT/EPUB/MOBI 文档常见）。
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();

		builder.Services.AddMauiBlazorWebView();
		builder.Services.AddSingleton<AppStore>();
		builder.Services.AddSingleton<ImageStore>();
		builder.Services.AddSingleton<SecretStore>();
		builder.Services.AddSingleton<AiChatService>();
		builder.Services.AddSingleton<ChatEngine>();
		builder.Services.AddSingleton<UiService>();
		builder.Services.AddSingleton<PlatformService>();

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
