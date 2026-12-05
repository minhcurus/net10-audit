services.AddHttpClient("api").ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler());
var handler = (HttpClientHandler)primary;
db.Database.Migrate();
