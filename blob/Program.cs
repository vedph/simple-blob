using Fusi.Cli.Auth.Commands;
using Fusi.Cli.Auth.Services;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using SimpleBlob.Cli.Commands;
using SimpleBlob.Cli.Services;
using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleBlob.Cli;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        CliAppContext.ConfigureLogging();

        // Ctrl+C cancels the running command gracefully
        using CancellationTokenSource cts = new();
        Console.CancelKeyPress += (_, e) =>
        {
            if (cts.IsCancellationRequested) return;
            e.Cancel = true;
            cts.Cancel();
        };

        try
        {
            // CLI settings injected into commands
            ServiceCollection registrations = new();
            registrations.AddSingleton<ICliAuthSettings>(_ => new CliAuthSettings
            {
                ApiRootUri = CliAppContext.ApiRootUri
            });

            CommandApp app = new(new TypeRegistrar(registrations));
            app.Configure(config =>
            {
                config.SetApplicationName("blob");
                config.SetApplicationVersion(
                    typeof(Program).Assembly.GetName().Version?.ToString(3)
                    ?? "");

                config.AddCommand<ListCommand>("list")
                    .WithDescription("Get a list of items")
                    .WithExample("list", "-n", "1", "-z", "10")
                    .WithExample("list", "-i", "texts|*", "-r", "-f", "ids.txt");

                config.AddCommand<GetInfoCommand>("get-info")
                    .WithDescription("Get information about an item")
                    .WithExample("get-info", "samples|doc1.xml");

                config.AddCommand<UploadCommand>("upload")
                    .WithDescription("Upload items from matching files")
                    .WithExample("upload", "./docs", "*.xml", "-r", "-c")
                    .WithExample("upload", "./docs", "*.xml", "--metasfx",
                        ".meta", "-d");

                config.AddCommand<DownloadCommand>("download")
                    .WithDescription("Download items matching the specified " +
                        "filters")
                    .WithExample("download", "./out", "-i", "samples|*");

                config.AddCommand<DeleteItemCommand>("delete")
                    .WithDescription("Delete the specified item")
                    .WithExample("delete", "samples|doc1.xml", "-y");

                config.AddCommand<AddPropertiesCommand>("add-props")
                    .WithDescription("Add or set the properties for a " +
                        "specified item")
                    .WithExample("add-props", "doc1.xml", "author=Vergilius");

                config.AddCommand<ListUsersCommand>("list-users")
                    .WithDescription("List user accounts");

                config.AddCommand<AddUserCommand>("add-user")
                    .WithDescription("Add a user account");

                config.AddCommand<AddUserRolesCommand>("add-user-roles")
                    .WithDescription("Add role(s) to a user");

                config.AddCommand<DeleteUserCommand>("delete-user")
                    .WithDescription("Delete the specified user account");

                config.AddCommand<DeleteUserRolesCommand>("delete-user-roles")
                    .WithDescription("Delete the specified roles from a user");

                config.AddCommand<UpdateUserCommand>("update-user")
                    .WithDescription("Update metadata for the specified user");

                config.AddCommand<ShowSettingsCommand>("settings")
                    .WithDescription("Show relevant tool settings");
            });

            return await app.RunAsync(args, cts.Token);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Unexpected error");
            AnsiConsole.WriteException(ex);
            return 2;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
}
