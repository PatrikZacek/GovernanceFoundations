using PriceDesk.Governed;

var app = await GovernedApplication.CreateAsync(args);
await app.RunAsync();
