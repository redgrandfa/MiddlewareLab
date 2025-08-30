namespace MiddlewareLab.Web;

public class MyGloballyInterceptException
{
    private readonly RequestDelegate _next;

    public MyGloballyInterceptException(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        //usage: 全域例外攔截 
        try
        {
            string indent = WebApplicationExtensions._indent + nameof(MyGloballyInterceptException);
            WebApplicationExtensions._indent += "\t";

            Console.WriteLine(indent + $" Before ");
            await _next(context);
            Console.WriteLine(indent + $" After ");
        }
        catch (Exception ex)
        {
            //_logger.LogError(ex, "Unhandled exception occurred");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Something went wrong.");
        }

    }
}