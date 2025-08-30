using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System.Net;

namespace MiddlewareLab.Web;


public static class WebApplicationExtensions
{
    public static string _indent = "";

    //管線（middleware pipeline）是 全域的請求處理鏈，請求從第一個中間件開始，依序經過每一個中間件
    //在 routing 之前就能切換邏輯分支或做預處理。
    
    /* 管線構建 API
    IApplicationBuilder
        .Use( middleware ) = add a middleware, like a mid node
        .UseMiddleware<T>() = add a middleware by a class T, like a mid node
        .Run( RequestDelegate handler ) = add a terminal middleware? endpoint?, like a end node

        .UseWhen( predicate, appD ) = 符合條件的，走分岔管線，走完會回到主管線  ( Q: 不該搭配 .Run(handler) ?? )

        // 根據條件，分岔出子管線（Map / MapWhen），不會回到主管線：

        .MapWhen( predicate, appD ) = 符合條件的，走分岔管線，走完不會回到主管線。 ( Q: .Run(handler)  可寫可不寫?? )
        .Map(path, appD) = = 符合條件的，走分岔管線，走完不會回到主管線。
    */

    public static void DemoPipelineAPI(this IApplicationBuilder app)
    {
        // .Use  兩種多載：
        // .Use(Func<HttpContext, Func<Task>     , Task>  middleware) 
        // .Use(Func<HttpContext, RequestDelegate, Task>  middleware) 

        // middleware引數 慣例寫為  async (context, next) => {}
        // middleware型別隨著next的型別自動推斷

        // next的型別又隨著 他的被呼叫方式自動推斷：
        // await next();            // 這樣寫時，next 的型別是 Func<Task> (底層是 RequestDelegate，被包裝成Func<Task>)
        // await next(context);     // 這樣寫時，next 的型別是 RequestDelegate
        app.Use(async (context, next) =>
        {
            _indent = "";
            Console.WriteLine("--------------------------------------------------------");


            string indent = _indent;
            _indent += "\t";

            Console.WriteLine(indent + " Before");
            // call next middleware 
            await next();           // type of next is inferred as Func<Task>
            //await next(context);  // type of next is inferred as RequestDelegate
            Console.WriteLine(indent + " After");
        });

        app.UseMiddleware<MyGloballyInterceptException>();

        //  Insert a conditionally executing pipeline：
        // .UseWhen(
        //      Func<HttpContext, bool> predicate,
        //      Action<IApplicationBuilder> configuration
        //  )

        // add a terminal middleware? endpoint?, like a end node
        // .Run( RequestDelegate handler )
        //app.Run(async context => { } );


        app.UseWhen(
            context => context.Request.Path.StartsWithSegments("/a"),
            appA => 
            {
                appA.Use(async (context, next) =>
                {
                    string indent = _indent + "/a";
                    _indent += "\t";

                    Console.WriteLine(indent + " Before");
                    await next();
                    Console.WriteLine(indent + " After");
                });
            }
        );

        // Conditionally appD：
        // .MapWhen(
        //      Func<HttpContext, bool> predicate,
        //      Action<IApplicationBuilder> configuration
        // )
        // .Map(
        //     string pathMatch,       // match url indent
        //     Action<IApplicationBuilder> configuration
        // )

        app.MapWhen(
            context => context.Request.Query.ContainsKey("QQQ"),
            appQQQ => 
            {
                //appQQQ.Run(async context =>
                //{
                //    string indent = _indent + ".MapWhen ContainsKey QQQ";
                //    _indent += "\t";
                //    Console.WriteLine(indent);
                //});
            }
        );

        app.Map( 
            "/d",
            appD => //型別是 IApplicationBuilder，不是 IEndpointRouteBuilder，
                    //這條IApplicationBuilder分支 pipeline 不會再執行 EndpointRoutingMiddleware
            {
                //((IEndpointRouteBuilder)appD).MapGet("/d", () => "/d"); // 會轉型失敗 = 不支援主管線的路由系統，如果要在分支內「繼續有路由」，要用 MapGroup（.NET 7 +）

                // 仍需要endpoint，靠 middleware 終止請求
                appD.Run(async context =>
                {
                    var x = context.GetRouteData();


                    string indent = _indent + ".Map /d";
                    _indent += "\t";
                    Console.WriteLine(indent);
                });
            }
        );

        // add a terminal middleware. 不會再繼續到 routing.
        // .Run( RequestDelegate handler )
        //app.Run(async context =>
        //{
        //    string indent = _indent + ".Run";
        //    _indent += "\t";
        //    Console.WriteLine(indent);
        //});
    }


    /* 路由相關 API（Minimal APIs 的核心）
    Map( path, delegate)	底層方法，可用來配合 MapMethods 自定義多個 HTTP Method
    MapMethods(path, methods, delegate)	精確綁定路徑與多個 method
    MapGet / MapPost / MapPut / MapDelete / MapPatch	對應特定 HTTP Method 與路徑的處理器
    
    MapFallback(...)    當request沒有匹配任何endpoint時（通常做 SPA route fallback），捕捉
    MapGroup(...)       (.NET 7+)建立路由群組，把多個 endpoint group 起來，方便套用共用的 middleware 與 indent
    
    MapControllers()    啟用 Controller-based endpoint，必須搭配 AddControllers()。（會掃描 [Controller] 標記的類別）
    MapRazorPages()     啟用 Razor Pages endpoint。
    */

    public static void DemoMinimalAPIs(this IEndpointRouteBuilder app)
    {
        // Minimal API endpoints
        app.MapGet("/", () => "Hello from Minimal API /");
        app.MapGet("/hello/{name}", (string name) => $"Hello {name}");

        // 支援多個 HTTP Method
        app.MapMethods("/multi", new[] { "GET", "POST" },
            () => "This matches GET or POST");

        // Fallback (常見於 SPA 前端 routing)
        app.MapFallback(() => "Fallback endpoint");

        // Group
        var group = app.MapGroup("/api"); // 類似一個「子 router」，之後在它上面定義的所有 endpoint 都會自動加上 /api
        group.MapGet("/users", () => new[] { "Alice", "Bob" });
        group.MapPost("/users", (string name) => $"Created {name}");

        // Controller & Razor Pages endpoints
        //app.MapControllers(); // require : builder.Services.AddControllers()
        //app.MapRazorPages();
    }

    // .NET 6+ 的 Minimal APIs 模型，
    // 把原本需要手動呼叫的 UseRouting / UseEndpoints 自動隱含在框架底層。
    // 也就是說，如果你只用 MapGet/MapPost/...，不需要再自己加 UseRouting/UseEndpoints。

    // 在 ASP.NET Core 3.x/5 時代必須手動寫：
    //app.UseRouting();

    //app.UseEndpoints(endpoints =>
    //{
    //    endpoints.MapControllers();
    //    endpoints.MapRazorPages();
    //    endpoints.MapGet("/", async context =>
    //    {
    //        await context.Response.WriteAsync("/");
    //    });
    //});

    // --------------------------------------------
    // Routing 與 Endpoint API 的角色與規則：
    // 1. UseRouting()中間件會把所有 endpoint 註冊成路由表，並在請求進來時比對，
    //    如果符合，會把找到的 endpoint 存到 HttpContext.GetEndpoint()，但不會執行。
    // 2. UseEndpoints()中間件會根據 HttpContext.GetEndpoint() 執行對應的處理器。
    // 3. MapXXX (MapGet/MapPost/MapControllers/MapRazorPages...) 同時完成
    //    「註冊路由 + 建立 endpoint」的工作。
    // 4. 在 UseRouting() 之後的中間件，才能存取 RouteValues。
    // 5. 在 Map/MapWhen 分支內，也可以再呼叫 UseRouting() 與 endpoint API，
    //    該分支會有自己的子路由表。

}


//build-in important middleware:

//UseStatusCodePages()
//讓 pipeline 能處理 404/500 之類的錯誤頁面或 JSON response，而不是空白頁。

//UseStaticFiles()
//處理靜態資源 (css/js/images)，通常在 pipeline 前段。

//UseAuthentication() / UseAuthorization()
//必須在 UseRouting() 之後、UseEndpoints() 之前。

//UseCors()
//設定跨來源請求規則，通常在 UseRouting() 之前或之後，取決於需求。

//UseSession()

