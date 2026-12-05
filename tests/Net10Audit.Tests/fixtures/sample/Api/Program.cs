using System.Runtime.Serialization.Formatters.Binary;
// new BinaryFormatter() in a comment must not be reported
/* WebHostBuilder inside a block comment
   must not be reported either */
var host = new WebHostBuilder();
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false); // WebApplicationBuilder.WebHost is not obsolete
var formatter = new BinaryFormatter();
app.MapGet("/x", () => 1).WithOpenApi();
public class Worker : BackgroundService { }
var message = "BinaryFormatter is gone; see https://learn.microsoft.com"; // the string must not be reported
