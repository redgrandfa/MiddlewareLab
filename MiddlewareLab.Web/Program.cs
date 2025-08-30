using Microsoft.AspNetCore.Builder;
using MiddlewareLab.Web;
using System;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

var app = builder.Build();

app.DemoPipelineAPI();
/* try type url:
/A
/D
/A?QQQ
/D?QQQ
*/
app.DemoMinimalAPIs();

app.Run(); // Run App 阻塞，host，listen，和app.Run( handler ) 是完全不同的東西


