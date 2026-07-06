# JESKO Desktop (admin / kassir / buxgalter) — o'rnatish

Bu ilova **self-contained** qilib paketlanadi — boshqa kompyuterga .NET o'rnatish **kerak emas**.

## 1. Setup yasash (dasturchi kompyuterida)
Kerak: **.NET 8 SDK** va **Inno Setup**.
1. `installer\publish.bat` ni ishga tushiring → `installer\publish\` hosil bo'ladi.
2. `installer\StoreDesktop.iss` ni Inno Setup'da oching → **Compile (F9)**.
3. `installer\Output\JESKO-Desktop-Setup.exe` hosil bo'ladi.

## 2. O'rnatish (admin/kassir/buxgalter kompyuterida)
1. `JESKO-Desktop-Setup.exe` ni ishga tushiring.
2. Ish stolida **JESKO Desktop** yorlig'i paydo bo'ladi.

## 3. Serverga ulanish (ko'pincha AVTOMATIK)
1. Ilovani oching → Login oynasi.
2. Ilova bitta WiFi/tarmoqdagi serverni **avtomatik topadi** va o'zi ulanadi —
   IP manzilni qo'lda yozish **shart emas**. Faqat server kompyuteri yoniq turishi kerak.
3. Agar tarmoqda bir nechta server topilsa, ilova ro'yxat ko'rsatadi — keraklisini tanlaysiz.
4. Foydalanuvchilar ro'yxati serverdan avtomatik yuklanadi.

### Agar avtomatik topilmasa (zaxira yo'l — qo'lda)
1. Login oynasi → yuqori o'ngdagi **\uD83D\uDDA7 Server** tugmasini bosing.
2. Server o'rnatilgan kompyuter manzilini yozing — faqat IP ham bo'ladi,
   masalan `192.168.1.2` (port avtomatik 5050 bo'ladi).
3. **Tekshirish** tugmasi bilan aloqani sinab ko'ring (yashil ✅ chiqsa — tayyor).
4. **Saqlash** bosing.

> Manzil bir marta saqlanadi va keyingi safar eslab qolinadi
> (`%AppData%\StoreSystem\client-config.json`).

## 4. Birinchi kirish
Yangi serverda standart admin: **login: `admin`**, **parol: `admin123`**.

## Yo'riqnoma tugmasi
Login oynasidagi chap paneldagi **ℹ️ Yo'riqnoma** tugmasi tizim haqida to'liq ma'lumotni
(qanday ishlaydi, talablar, maxfiylik, ishlab chiquvchi va admin aloqalari) ko'rsatadi.

## Muammolar
- "Server bilan aloqa yo'q": server kompyuterida **"J"** ikonka ishlayotganini,
  ikkala qurilma **bitta WiFi**da ekanini tekshiring. Kerak bo'lsa **\uD83D\uDDA7 Server**
  tugmasi orqali IP ni qo'lda kiriting.
- Server IP'sini bilish: server PC da "J" ikonka → Sozlamalar → IP manzillar ro'yxati.
