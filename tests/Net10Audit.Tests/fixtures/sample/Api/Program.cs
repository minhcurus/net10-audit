using System.Runtime.Serialization.Formatters.Binary;
// new BinaryFormatter() in a comment must not be reported
/* WebHostBuilder inside a block comment
   must not be reported either */
var host = new WebHostBuilder();
var formatter = new BinaryFormatter();
app.MapGet("/x", () => 1).WithOpenApi();
public class Worker : BackgroundService { }
