# مدیریت اشخاص با کنترلر ASP.NET Core و Protobuf

این پروژهٔ .NET 10 پنج عملیات ایجاد، دریافت، فهرست، ویرایش و حذف را در [PeopleController](Controllers/PeopleController.cs) ارائه می‌کند. کنترلر پیام باینری Protobuf را می‌خواند، متد مربوط را در [PeopleService](PeopleService.cs) صدا می‌زند و پاسخ را به Protobuf تبدیل می‌کند. داده‌ها در حافظه‌اند و با توقف سرور پاک می‌شوند.

## اجرای دمو

[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) لازم است. برای دریافت همین نسخه از GitHub، شاخهٔ `simple` را بگیرید.

```sh
git clone --branch simple --single-branch https://github.com/mohammadzaferanloo/Rira.git RiraSimple
cd RiraSimple
```

**در Visual Studio** فایل [SimpleCrud.csproj](SimpleCrud.csproj) را باز کنید. کنار دکمهٔ اجرا، پروفایل `Demo` را انتخاب کنید و `Ctrl+F5` بزنید.

**در ترمینال** از پوشهٔ پروژه همین یک دستور را اجرا کنید.

```sh
dotnet run -- --demo
```

[دمو](Demo.cs) یک سرور محلی راه می‌اندازد، با `HttpClient` به هر پنج اکشن کنترلر درخواست می‌فرستد و در پایان سرور را می‌بندد. آخرین خط نتیجهٔ جست‌وجوی مجدد شخص حذف‌شده است.

```text
1. Create   ID = 1
2. Get      Sara Ahmadi, 2000-02-29
3. Update   Sara Karimi
4. List     ID = 1, Sara Karimi
5. Delete   ID = 1
6. Get      NotFound (expected after delete)
```

## فراخوانی کنترلر

پروفایل `Server` یا دستور `dotnet run` سرور را روی `http://127.0.0.1:50052` روشن نگه می‌دارد. دمو پورت آزاد جداگانه‌ای می‌گیرد. هر پنج عملیات از `POST` روی HTTP/2 و نوع محتوای `application/protobuf` استفاده می‌کنند. بدنهٔ درخواست مستقیماً بایت‌های پیام [people.proto](people.proto) است. حداکثر اندازهٔ آن ۶۴ کیلوبایت است.

| مسیر | پیام ورودی | پاسخ موفق |
| --- | --- | --- |
| `/rpc/people/Create` | `Person` بدون شناسه | `Person` با شناسه |
| `/rpc/people/Get` | `PersonId` | `Person` |
| `/rpc/people/List` | `Empty` با بدنهٔ صفر بایتی | `PersonList` |
| `/rpc/people/Update` | `Person` کامل با شناسه | `Person` |
| `/rpc/people/Delete` | `PersonId` | `Empty` |

برای کلاینت‌های قبلی، [سرویس gRPC](PeopleGrpcService.cs) نیز روی همین سرور در دسترس است. از Postman می‌توان با وارد کردن فایل پروتو، انتخاب سرویس `people.People` و غیرفعال کردن TLS این مسیر را امتحان کرد. هر دو مسیر از همان فهرست استفاده می‌کنند. این تنظیم مخصوص اجرای محلی با دادهٔ آزمایشی است.

## راهنمای ارائهٔ یک‌دقیقه‌ای

۱. **قرارداد** را در [people.proto](people.proto) نشان دهید. پیام `Person` شامل شناسه، نام، نام خانوادگی و تاریخ تولد است. شمارهٔ ۴ رزرو شده تا پیام‌های قدیمی همچنان درست خوانده شوند. تاریخ تولد شمارهٔ ۵ را حفظ کرده است.

۲. **مسیر درخواست** را در [Program.cs](Program.cs) دنبال کنید. `AddControllers` امکانات کنترلر را ثبت و `MapControllers` مسیرهای آن را فعال می‌کند. کنترلر برای هر درخواست ساخته می‌شود. `AddSingleton<PeopleService>` فهرست را بین درخواست‌ها مشترک نگه می‌دارد.

۳. **ثبت شخص** را در [اکشن Create](Controllers/PeopleController.cs) نشان دهید. `Person.Parser` پیام را می‌خواند. `people.Create` ورودی را بررسی می‌کند، شناسه می‌سازد و شخص را به فهرست اضافه می‌کند. `lock` دسترسی هم‌زمان به فهرست و شمارندهٔ شناسه را کنترل می‌کند. دو شخص با نام و تاریخ تولد یکسان، شناسه‌های متفاوت می‌گیرند.

۴. **دمو** را از [Demo.cs](Demo.cs) اجرا کنید. نام خانوادگی از Ahmadi به Karimi تغییر می‌کند و فهرست مقدار تازه را نشان می‌دهد. بعد از حذف، درخواست دریافت همان شناسه خطای `NotFound` می‌گیرد.

## اگر عملیات خطا داشت چه کنیم؟

متد `Call` داخل کنترلر با `try/catch` خطاهای شناخته‌شده را به پیام باینری `RpcError` شامل کد و توضیح تبدیل می‌کند. درخواست JSON با وضعیت ۴۱۵ در مرحلهٔ انتخاب اکشن رد می‌شود.

| وضعیت HTTP و کد خطا | دلیل | اقدام |
| --- | --- | --- |
| `400 InvalidArgument` | پیام خراب، نام یا نام خانوادگی خالی، شناسه یا تاریخ نامعتبر | ورودی را اصلاح کنید. تاریخ میلادی را با قالب `yyyy-MM-dd` وارد کنید. تاریخ آینده پذیرفته نمی‌شود. |
| `404 NotFound` | شناسه در فهرست وجود ندارد | فهرست را دوباره بخوانید و شناسه را بررسی کنید. |

اگر ارتباط هنگام ثبت قطع شد، ممکن است سرور شخص را ذخیره کرده باشد. تکرار خودکار `Create` می‌تواند رکورد دوم بسازد. برای تکرار مطمئن در نسخهٔ عملیاتی می‌توان شناسهٔ یکتای درخواست را همراه نتیجهٔ ثبت ذخیره کرد.

## منابع

[کنترلرهای ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/web-api/?view=aspnetcore-10.0) · [نوع محتوای Protobuf](https://protobuf.dev/reference/protobuf/mime-types/) · [راهنمای proto3](https://protobuf.dev/programming-guides/proto3/) · [gRPC در ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/grpc/aspnetcore?view=aspnetcore-10.0)
