using __Game__.Server;
using __Game__.Service.Logic;

var store = Path.Combine(AppContext.BaseDirectory, "sign-in-data");
await using var host = SampleServer.Create(new SignInService(store, TimeProvider.System), 5078);
await host.RunAsync();
