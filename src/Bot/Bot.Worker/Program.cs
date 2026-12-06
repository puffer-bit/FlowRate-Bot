using Bot.Localization;
using Bot.Worker;
using Bot.Worker.Moderation;
using Bot.Worker.Music;
using Client.Hosting;
using Client.Hybrid;
using Microsoft.Extensions.Options;

// Published, relative paths (appsettings.json, data, the avatar, the words) are next to the executable wherever it is
// started from; in development, in the project folder that dotnet run starts in
var development = string.Equals(Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"), "Development",
    StringComparison.OrdinalIgnoreCase);
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = development ? Directory.GetCurrentDirectory() : AppContext.BaseDirectory
});

builder.Services.AddOptions<ServerOptions>().BindConfiguration(ServerOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<BotOptions>().BindConfiguration(BotOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<BotOptions>, BotOptionsValidator>();
// The language of the chats, checked by the validator above
builder.Services.AddSingleton(services =>
    Texts.For(services.GetRequiredService<IOptions<BotOptions>>().Value.Language)!);

// AddFlowRateClient takes them while registering, before the options above exist
var bot = builder.Configuration.GetSection(BotOptions.Section).Get<BotOptions>() ?? new BotOptions();
var storage = builder.Configuration.GetSection(StorageOptions.Section).Get<StorageOptions>() ?? new StorageOptions();
builder.Services.AddFlowRateClient(options =>
{
    options.DeviceName = bot.DeviceName;
    options.StateDirectory = string.IsNullOrWhiteSpace(storage.Directory) ? null : storage.Directory;
});
// Voice channels for the music: the voice is PCM that AudioPlayer writes, no media engine needed
builder.Services.AddFlowRateHybrid();
builder.Services.AddOptions<MusicOptions>().BindConfiguration(MusicOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<MusicOptions>, MusicOptionsValidator>();
builder.Services.AddSingleton<YtDlp>();
builder.Services.AddSingleton<MusicService>();

builder.Services.AddOptions<ModerationOptions>().BindConfiguration(ModerationOptions.Section).ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<ModerationOptions>, ModerationOptionsValidator>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AvatarSetup>();
builder.Services.AddSingleton<ModerationService>();
builder.Services.AddHostedService<ChatBot>();
await builder.Build().RunAsync();
