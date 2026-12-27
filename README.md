# مدیریت اشخاص با Clean Architecture، CQRS و SQL Server

این سرویس با .NET 10، مدل دامنهٔ DDD و EF Core ساخته شده است. [کنترلر ASP.NET Core](src/People.Api/Controllers/PeopleController.cs) و [سرویس gRPC](src/People.Api/PeopleEndpoint.cs) پنج عملیات ایجاد، دریافت، فهرست، ویرایش و حذف را با [پیام‌های Protobuf](src/People.Api/Protos/people.proto) روی HTTP/2 ارائه می‌کنند. هر دو از یک پایگاه SQL Server استفاده می‌کنند.

نسخهٔ آموزشی با داده‌های موقت در شاخهٔ [simple](https://github.com/mohammadzaferanloo/Rira/tree/simple) قرار دارد.

## اجرای محلی

پیش‌نیازها [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) و دسترسی به SQL Server هستند. در ویندوز، تنظیم پیش‌فرض به `(localdb)\MSSQLLocalDB` با حساب ویندوز متصل می‌شود. از ریشهٔ مخزن اجرا کنید.

```sh
dotnet restore Rira.slnx
dotnet run --project src/People.Api --configuration Release --no-launch-profile
```

سرویس روی `127.0.0.1:50051` گوش می‌دهد. اولین اجرا در صورت داشتن مجوز لازم، دیتابیس `RiraPeople` و جدول‌های `dbo.People` و `dbo.PersonNationalCodes` را با [مهاجرت‌ها](src/People.Infrastructure/Migrations) ایجاد می‌کند. انتقال داده‌های قدیمی از SQLite در این مهاجرت انجام نمی‌شود.

برای استفاده از نمونهٔ محلی SQL Server با حساب ویندوز، پیش از اجرا در PowerShell متغیر زیر را تنظیم کنید.

```powershell
$env:ConnectionStrings__People = 'Server=localhost;Database=RiraPeople;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
```

در سیستم‌های دیگر، `ConnectionStrings__People` را با رشتهٔ اتصال همان سرور از طریق تنظیمات محیط یا مخزن اسرار تأمین کنید. تنظیم اعتماد به گواهی محلی صرفاً برای توسعه است.

### مدیریت مهاجرت در استقرار

[مهاجرت جداسازی کد ملی](src/People.Infrastructure/Migrations/20261227175604_MoveNationalCodeOutOfPeople.cs) ابتدا کدهای قبلی را همراه با شناسهٔ هر شخص به `dbo.PersonNationalCodes` منتقل می‌کند و سپس ستون `NationalCode` را از `dbo.People` حذف می‌کند. پیش از ارتقا، نسخهٔ قبلی سرویس را متوقف کنید چون به ستون قدیمی وابسته است. [آزمون مهاجرت](tests/People.Tests/NationalCodeMigrationTests.cs) حفظ داده‌ها در ارتقا و بازگشت را بررسی می‌کند.

برای استقرار کنترل‌شده، ابتدا اسکریپت زیر را تولید و بررسی کنید، آن را به کمک حساب مجاز روی پایگاه هدف اجرا کنید و برنامه را با `Database__ApplyMigrations=false` راه‌اندازی کنید. در این حالت حساب برنامه نیازی به اجرای مهاجرت در شروع کار ندارد.

```sh
dotnet tool restore
dotnet ef migrations script --idempotent --project src/People.Infrastructure --startup-project src/People.Api --output people.sql
```

## معماری و مسیر درخواست

جهت پیکان‌ها وابستگی پروژه‌ها در زمان ساخت را نشان می‌دهد.

```mermaid
flowchart LR
    Api[People.Api] --> App[People.Application]
    Api -->|DI| Infra[People.Infrastructure]
    App --> Domain[People.Domain]
    Infra --> App
    Infra --> Domain
```

| لایه | مسئولیت |
| --- | --- |
| [Domain](src/People.Domain) | ریشهٔ تجمیع `Person` و شیء مقداری `NationalCode` قواعد ثبت و ویرایش را حفظ می‌کنند. |
| [Application](src/People.Application) | هر مورد کاربرد یک پیام و یک Handler دارد. [قراردادهای دسترسی به داده](src/People.Application/Ports.cs) در این لایه هستند. |
| [Infrastructure](src/People.Infrastructure) | پیاده‌سازی قراردادهای خواندن و نوشتن، نگاشت EF Core، مهاجرت و تبدیل خطاهای SQL Server را انجام می‌دهد. |
| [Api](src/People.Api) | ورودی شبکه، تبدیل Protobuf، مدیریت وضعیت پاسخ و ثبت وابستگی‌ها در [Program.cs](src/People.Api/Program.cs) را بر عهده دارد. |

**مسیر نوشتن** در [PeopleRpc](src/People.Api/PeopleRpc.cs) یک پیام `CreatePersonCommand`، `UpdatePersonCommand` یا `DeletePersonCommand` ساخته می‌شود. [هندلرهای فرمان](src/People.Application/Commands) روی مدل دامنه کار می‌کنند. [مخزن](src/People.Infrastructure/SqlPersonRepository.cs) تغییرات را در یک `SaveChangesAsync` ذخیره می‌کند. در ایجاد و ویرایش، نتیجهٔ ذخیره‌شده برای سازگاری با قرارداد به کلاینت بازمی‌گردد.

**مسیر خواندن** در [هندلرهای پرس‌وجو](src/People.Application/Queries) درخواست `GetPersonQuery` یا `ListPeopleQuery` به `IPeopleReader` می‌رسد. [خوانندهٔ SQL](src/People.Infrastructure/SqlPeopleReader.cs) داده‌ها را با `AsNoTracking` به `PersonDto` تبدیل می‌کند. برای صفحه‌بندی تنها یک ردیف بیشتر از اندازهٔ صفحه خوانده می‌شود تا وجود صفحهٔ بعد مشخص شود.

برای این CRUD، جداسازی خواندن و نوشتن در سطح مدل و مسیر اجرا انجام شده است. هر دو مسیر به یک دیتابیس وصل می‌شوند و Handlerها مستقیماً با تزریق وابستگی فراخوانی می‌شوند.

## آزمون‌ها

```sh
dotnet test Rira.slnx --configuration Release
```

آزمون‌های [دامنه](tests/People.Tests/DomainTests.cs)، [کاربرد](tests/People.Tests/ApplicationTests.cs) و [معماری](tests/People.Tests/ArchitectureTests.cs) به SQL Server نیاز ندارند. [آزمون‌های یکپارچه](tests/People.Tests/PeopleServiceTests.cs) از Kestrel، کنترلر، کلاینت gRPC و SQL Server واقعی استفاده می‌کنند. [فیکسچر آزمون](tests/People.Tests/SqlServerFixture.cs) پایگاهی با نام یکتای `RiraTests_<guid>` می‌سازد و پس از پایان آن را حذف می‌کند. حساب آزمون باید مجوز ساخت و حذف پایگاه آزمایشی را داشته باشد.

پیش‌فرض آزمون در ویندوز LocalDB است. برای انتخاب سرور دیگر، رشتهٔ اتصال آزمون را در `RIRA_TEST_SQLSERVER` قرار دهید. در سیستم‌های غیر ویندوزی بدون این متغیر، آزمون‌های یکپارچه با وضعیت Skipped گزارش می‌شوند. [CI](.github/workflows/test.yml) روی ویندوز، هم تطابق مدل با مهاجرت و هم مجموعهٔ کامل آزمون‌ها را بررسی می‌کند.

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
- **ویرایش** هر چهار فیلد قابل تغییر را با هم جایگزین می‌کند. ستون `rowversion` تغییر هم‌زمان یک ردیف بین بارگذاری و ذخیرهٔ همان فرمان را تشخیص می‌دهد. نسخه در پیام کلاینت وجود ندارد، بنابراین قدیمی بودن داده‌ای که پیش از شروع درخواست ویرایش در کلاینت بوده قابل تشخیص نیست.
- **فهرست** به ترتیب صعودی شناسه است. اندازهٔ صفحه پیش‌فرض ۲۰ و سقف آن ۱۰۰ است. برای ادامه، مقدار `nextAfterId` را در `afterId` بفرستید. صفر یا نبود این فیلد در خروجی JSON یعنی صفحهٔ دیگری وجود ندارد.

در [نگاشت EF Core](src/People.Infrastructure/PeopleDbContext.cs)، هر `Person` با `SplitToTable` در دو جدول ذخیره می‌شود. `People` شامل شناسه، نام، نام خانوادگی، تاریخ تولد و `RowVersion` است. در `PersonNationalCodes`، ستون `PersonId` هم کلید اصلی و هم کلید خارجی به `People.Id` است. ستون `NationalCode` از نوع `char(10)` است و نمایهٔ یکتا دارد. با حذف شخص، رکورد کد ملی او هم حذف می‌شود. هنگام تغییر کد ملی، [مخزن](src/People.Infrastructure/SqlPersonRepository.cs) کل شخص را در یک تراکنش ذخیره می‌کند تا کنترل هم‌زمانی با `RowVersion` برقرار بماند.

## در صورت خطا چه کنیم؟

[زیرساخت](src/People.Infrastructure/SqlExecution.cs) خطاهای شناخته‌شدهٔ SQL Server را به خطاهای لایهٔ کاربرد تبدیل می‌کند. کنترلر و سرویس gRPC با `try/catch` و [یک نگاشت مشترک](src/People.Api/RpcFailure.cs) به این خطاها پاسخ می‌دهند. کنترلر پیام باینری `RpcError` برمی‌گرداند. ارسال JSON به کنترلر با وضعیت ۴۱۵ رد می‌شود. کلاینت gRPC کد وضعیت را در `RpcException` دریافت می‌کند.

| کد خطا | وضعیت | اقدام پیشنهادی کلاینت |
| --- | --- | --- |
| `InvalidArgument` | ۴۰۰، پیام، فیلد، شناسه یا صفحه‌بندی نامعتبر | ورودی مشخص‌شده در پیام را اصلاح کنید. |
| `NotFound` | ۴۰۴، شخص پیدا نشد | شناسه را بررسی یا فهرست را به‌روز کنید. |
| `AlreadyExists` | ۴۰۹، کد ملی تکراری | رکورد موجود را بررسی کنید. درخواست مشابه را تکرار نکنید. |
| `Aborted` | ۴۰۹، ردیف در حین عملیات تغییر کرد یا حذف شد | نسخهٔ فعلی را دوباره بخوانید و دربارهٔ اعمال تغییر تصمیم بگیرید. |
| `Unavailable` | ۵۰۳، مهلت اجرای دستور یا انتظار برای قفل تمام شد یا بن‌بست رخ داد | برای خواندن، تعداد محدودی تلاش با فاصلهٔ افزایشی و کمی تأخیر تصادفی در نظر بگیرید. |
| `Cancelled` یا `DeadlineExceeded` | لغو درخواست یا پایان مهلت | برای نوشتن، ابتدا نتیجه را از سرور بررسی کنید. |
| `Internal` | ۵۰۰، خطای پیش‌بینی‌نشدهٔ ذخیره‌سازی | برای پیگیری، `trace_id` پیام کنترلر یا `trace-id` متادیتای انتهای پاسخ gRPC را نگه دارید. |

**اگر پاسخ ثبت به دست کلاینت نرسید چه می‌شود؟** ممکن است تغییر پیش از قطع ارتباط ثبت شده باشد. پس از قطع ارتباط در `Update`، با `Get` نتیجه را بررسی کنید. برای تکرار مطمئن `Create` در نسخهٔ عملیاتی می‌توان کلید یکتای درخواست و نتیجه را در همان تراکنش ذخیره کرد. این نسخه نوشتن را خودکار تکرار نمی‌کند.

**محدودهٔ استفاده** این نمونه برای اجرای محلی با دادهٔ آزمایشی و بدون TLS یا احراز هویت تنظیم شده است. پیش از استفاده با دادهٔ واقعی باید ارتباط رمزگذاری شود، دسترسی به عملیات محدود شود و فایل پایگاه داده و نسخه‌های پشتیبان حفاظت شوند. مسیر خطای داخلی نوع خطا و شناسهٔ پیگیری را ثبت می‌کند و مقادیر هویتی درخواست را در گزارش نمی‌نویسد.

## منابع

- [کنترلرها در ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/web-api/?view=aspnetcore-10.0) و [نوع محتوای Protobuf](https://protobuf.dev/reference/protobuf/mime-types/)
- [تعریف پیام‌ها در proto3](https://protobuf.dev/programming-guides/proto3/) و [راه‌اندازی gRPC با ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/grpc/aspnetcore?view=aspnetcore-10.0)
- [کدهای وضعیت gRPC](https://grpc.io/docs/guides/status-codes/)، [مهلت تماس](https://grpc.io/docs/guides/deadlines/) و [سیاست تکرار](https://grpc.io/docs/guides/retry/)
- [Clean Architecture](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures)، [طراحی مدل دامنه](https://learn.microsoft.com/en-us/dotnet/architecture/microservices/microservice-ddd-cqrs-patterns/microservice-domain-model) و [CQRS](https://learn.microsoft.com/en-us/azure/architecture/patterns/cqrs)
- [SQL Server در EF Core](https://learn.microsoft.com/en-us/ef/core/providers/sql-server/)، [اعمال مهاجرت‌ها](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying) و [رهگیری تغییرات](https://learn.microsoft.com/en-us/ef/core/querying/tracking)
