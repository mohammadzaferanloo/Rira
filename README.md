# مدیریت اشخاص با کنترلر ASP.NET Core و Protocol Buffers

[کنترلر اشخاص](src/People.Api/Controllers/PeopleController.cs) پنج عملیات روی HTTP/2 با پیام‌های باینری Protobuf ارائه می‌کند. [ورودی gRPC](src/People.Api/PeopleEndpoint.cs) نیز برای کلاینت‌های قبلی در دسترس است. هر دو از [قرارداد یکسان](src/People.Api/Protos/people.proto)، [منطق مشترک](src/People.Api/PeopleOperations.cs) و یک پایگاه SQLite استفاده می‌کنند.

## اجرا و آزمون

پس از نصب [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)، دستورهای زیر را در ریشهٔ مخزن اجرا کنید.

```sh
dotnet test Rira.slnx --configuration Release
dotnet run --project src/People.Api --configuration Release
```

سرور به‌صورت پیش‌فرض روی `127.0.0.1:50051` گوش می‌دهد. در اجرای بالا، فایل `src/People.Api/people.db` و جدول اشخاص خودکار ساخته می‌شوند. مسیر و زمان انتظار پایگاه داده را می‌توان با متغیر محیطی `ConnectionStrings__People` تغییر داد.

[آزمون‌های یکپارچه](tests/People.Tests/PeopleServiceTests.cs) با یک سرور واقعی Kestrel، کلاینت gRPC و فایل موقت جداگانه برای هر آزمون اجرا می‌شوند. سناریوها شامل چرخهٔ کامل CRUD، صفحه‌بندی پس از حذف، اعتبارسنجی، ثبت هم‌زمان کد تکراری، ماندگاری پس از راه‌اندازی مجدد، قفل پایگاه و خطای داخلی هستند.

## فراخوانی کنترلر

همهٔ اکشن‌ها به روش `POST` در مسیر `/rpc/people/[action]` ارائه می‌شوند. کلاینت باید روی HTTP/2، پیام باینری Protobuf را مستقیماً با نوع محتوای `application/protobuf` ارسال کند. اندازهٔ بدنهٔ درخواست حداکثر ۶۴ کیلوبایت است. [آزمون کنترلر](tests/People.Tests/PeopleServiceTests.cs) نمونهٔ قابل اجرای فراخوانی هر پنج عملیات با `HttpClient` را دارد.

| مسیر | پیام ورودی | پاسخ موفق |
| --- | --- | --- |
| `/rpc/people/Create` | `CreatePersonRequest` | `Person` |
| `/rpc/people/Get` | `GetPersonRequest` | `Person` |
| `/rpc/people/List` | `ListPeopleRequest` | `ListPeopleResponse` |
| `/rpc/people/Update` | `UpdatePersonRequest` | `Person` |
| `/rpc/people/Delete` | `DeletePersonRequest` | `google.protobuf.Empty` |

برای نمونه، اگر `http` یک `HttpClient` با HTTP/2 و سیاست `RequestVersionExact` باشد، برای خواندن شخص شمارهٔ ۱ از کد زیر استفاده کنید. در این مثال فضای نام‌های `Google.Protobuf` و `People.V1` وارد شده‌اند.

```csharp
var request = new GetPersonRequest { Id = 1 };
using var body = new ByteArrayContent(request.ToByteArray());
body.Headers.ContentType = new("application/protobuf");
using var response = await http.PostAsync("http://127.0.0.1:50051/rpc/people/Get", body);
var bytes = await response.Content.ReadAsByteArrayAsync();
if (response.IsSuccessStatusCode)
    Console.WriteLine(Person.Parser.ParseFrom(bytes).FirstName);
else if (response.Content.Headers.ContentType?.MediaType == "application/protobuf")
    Console.WriteLine(RpcError.Parser.ParseFrom(bytes).Code);
else
    Console.WriteLine(response.StatusCode);
```

## فراخوانی مستقیم gRPC

در ترمینال دوم و از ریشهٔ مخزن، با [grpcurl](https://github.com/fullstorydev/grpcurl) می‌توانید مراحل زیر را اجرا کنید. JSON در این مثال‌ها ورودی ابزار است. پیام‌ها روی شبکه با Protobuf ردوبدل می‌شوند.

```sh
grpcurl -plaintext -import-path src/People.Api/Protos -proto people.proto -d '{"firstName":"سارا","lastName":"احمدی","nationalCode":"۰۱۲۳۴۵۶۷۸۹","birthDate":"2000-02-29"}' 127.0.0.1:50051 people.v1.PeopleService/Create
```

در یک پایگاه تازه، خروجی اولین ثبت به این شکل است.

```json
{
  "id": "1",
  "firstName": "سارا",
  "lastName": "احمدی",
  "nationalCode": "0123456789",
  "birthDate": "2000-02-29"
}
```

اگر شناسهٔ دیگری دریافت کردید، مقدار `id` را در درخواست‌های بعدی عوض کنید. نمونه‌ها برای Bash و PowerShell 7.3 به بالا نوشته شده‌اند.

```sh
grpcurl -plaintext -import-path src/People.Api/Protos -proto people.proto -d '{"id":"1"}' 127.0.0.1:50051 people.v1.PeopleService/Get

grpcurl -plaintext -import-path src/People.Api/Protos -proto people.proto -d '{"pageSize":10}' 127.0.0.1:50051 people.v1.PeopleService/List

grpcurl -plaintext -import-path src/People.Api/Protos -proto people.proto -d '{"id":"1","firstName":"سارا","lastName":"کریمی","nationalCode":"0123456789","birthDate":"2000-02-29"}' 127.0.0.1:50051 people.v1.PeopleService/Update

grpcurl -plaintext -import-path src/People.Api/Protos -proto people.proto -d '{"id":"1"}' 127.0.0.1:50051 people.v1.PeopleService/Delete
```

برای مشاهدهٔ دو خطای متداول، پیش از حذف همان درخواست `Create` را تکرار کنید تا `AlreadyExists` دریافت کنید. پس از حذف نیز `Get` برای همان شناسه باید `NotFound` برگرداند.

## قرارداد و تصمیم‌های طراحی

- **شناسه** از نوع `int64` است. پایگاه داده آن را تولید می‌کند و شناسهٔ حذف‌شده را دوباره تخصیص نمی‌دهد.
- **نام و نام خانوادگی** پس از حذف فاصله‌های ابتدا و انتها، هرکدام باید بین ۱ تا ۱۰۰ نویسه و بدون نویسهٔ کنترلی باشند.
- **کد ملی** رشته‌ای ده‌رقمی است. رقم‌های فارسی و عربی به لاتین تبدیل می‌شوند و صفر ابتدایی حفظ می‌شود. کنترل فعلی شامل قالب و یکتایی است. بررسی رقم کنترلی و استعلام هویت در این نمونه انجام نمی‌شود.
- **تاریخ تولد** یک تاریخ میلادی معتبر با قالب `yyyy-MM-dd` است. با `DateOnly` بررسی می‌شود و حداکثر می‌تواند امروز بر مبنای UTC باشد.
- **ویرایش** هر چهار فیلد قابل تغییر را با هم جایگزین می‌کند. در دو ویرایش هم‌زمان، آخرین نوشتن موفق باقی می‌ماند. برای جلوگیری از بازنویسی تغییرات کاربر دیگر می‌توان نسخهٔ رکورد را به شرط ویرایش اضافه کرد.
- **فهرست** به ترتیب صعودی شناسه است. اندازهٔ صفحه پیش‌فرض ۲۰ و سقف آن ۱۰۰ است. برای ادامه، مقدار `nextAfterId` را در `afterId` بفرستید. صفر یا نبود این فیلد در خروجی JSON یعنی صفحهٔ دیگری وجود ندارد.

[لایهٔ ذخیره‌سازی](src/People.Api/PeopleStore.cs) مقادیر ورودی را با پارامتر به SQLite می‌دهد. هر تغییر با یک دستور اتمیک انجام می‌شود. قید `UNIQUE` روی کد ملی باعث می‌شود اگر دو درخواست هم‌زمان برسند، فقط یکی موفق شود. درج و ویرایش با `RETURNING` همان ردیف تغییرکرده را برمی‌گردانند.

## در صورت خطا چه کنیم؟

[PeopleOperations](src/People.Api/PeopleOperations.cs) ورودی‌ها را بررسی و خطاهای SQLite را مدیریت می‌کند. کنترلر داخل `try/catch` پیام خراب و خطاهای عملیات را به `RpcError` باینری تبدیل می‌کند. کد، پیام و در خطای داخلی شناسهٔ پیگیری در پاسخ قرار دارند. ارسال JSON به کنترلر با وضعیت ۴۱۵ رد می‌شود. کلاینت gRPC همچنان کد وضعیت را در `RpcException` دریافت می‌کند.

| کد خطا | وضعیت | اقدام پیشنهادی کلاینت |
| --- | --- | --- |
| `InvalidArgument` | ۴۰۰، پیام، فیلد، شناسه یا صفحه‌بندی نامعتبر | ورودی مشخص‌شده در پیام را اصلاح کنید. |
| `NotFound` | ۴۰۴، شخص پیدا نشد | شناسه را بررسی یا فهرست را به‌روز کنید. |
| `AlreadyExists` | ۴۰۹، کد ملی تکراری | رکورد موجود را بررسی کنید. درخواست مشابه را تکرار نکنید. |
| `Unavailable` | ۵۰۳، پایگاه داده پس از مهلت انتظار همچنان قفل است | برای خواندن، تعداد محدودی تلاش با فاصلهٔ افزایشی و کمی تأخیر تصادفی در نظر بگیرید. |
| `Cancelled` یا `DeadlineExceeded` | لغو درخواست یا پایان مهلت | برای نوشتن، ابتدا نتیجه را از سرور بررسی کنید. |
| `Internal` | ۵۰۰، خطای پیش‌بینی‌نشدهٔ ذخیره‌سازی | برای پیگیری، `trace_id` پیام کنترلر یا `trace-id` متادیتای انتهای پاسخ gRPC را نگه دارید. |

**اگر پاسخ ثبت به دست کلاینت نرسید چه می‌شود؟** ممکن است تغییر در SQLite ثبت شده باشد. درایور SQLite عملیات را هم‌زمان اجرا می‌کند و لغو تماس پس از شروع نوشتن تضمینی برای بازگرداندن تغییر نیست. برای نمونه، پس از قطع ارتباط در `Update`، با `Get` نتیجه را بررسی کنید. برای پشتیبانی از تکرار مطمئن `Create` در نسخهٔ عملیاتی می‌توان کلید یکتای درخواست و نتیجه را در همان تراکنش ذخیره کرد تا ارسال مجدد همان پاسخ را برگرداند. این نسخه نوشتن را خودکار تکرار نمی‌کند.

**محدودهٔ استفاده** این نمونه برای اجرای محلی با دادهٔ آزمایشی و بدون TLS یا احراز هویت تنظیم شده است. پیش از استفاده با دادهٔ واقعی باید ارتباط رمزگذاری شود، دسترسی به عملیات محدود شود و فایل پایگاه داده و نسخه‌های پشتیبان حفاظت شوند. مسیر خطای داخلی نوع خطا و شناسهٔ پیگیری را ثبت می‌کند و مقادیر هویتی درخواست را در گزارش نمی‌نویسد.

## منابع

- [کنترلرها در ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/web-api/?view=aspnetcore-10.0) و [نوع محتوای Protobuf](https://protobuf.dev/reference/protobuf/mime-types/)
- [تعریف پیام‌ها در proto3](https://protobuf.dev/programming-guides/proto3/) و [راه‌اندازی gRPC با ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/grpc/aspnetcore?view=aspnetcore-10.0)
- [کدهای وضعیت gRPC](https://grpc.io/docs/guides/status-codes/)، [مهلت تماس](https://grpc.io/docs/guides/deadlines/) و [سیاست تکرار](https://grpc.io/docs/guides/retry/)
- [مدیریت خطا در Microsoft.Data.Sqlite](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/database-errors)، [محدودیت اجرای ناهم‌زمان](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/async)، [کدهای خطای SQLite](https://www.sqlite.org/rescode.html) و [دستور RETURNING](https://sqlite.org/lang_returning.html)
