# JESKO Desktop — Litsenziya tizimi (ishlab chiquvchi uchun)

Desktop ilova endi **ochilishidan oldin litsenziya so'raydi**. Litsenziya
asimmetrik **ECDSA P-256** imzo bilan tekshiriladi — ya'ni Desktop ichida
faqat OCHIQ kalit bo'ladi va uni decompile qilishsa ham soxta kod yasab bo'lmaydi.

## BIR MARTALIK SOZLASH (faqat siz qilasiz)
1. `LicenseGenerator` ilovasini birinchi marta oching — u kalit juftini yaratadi.
2. Generatordagi **"Ochiq kalitni nusxalash"** tugmasini bosing.
3. Bu loyihadagi `Licensing/LicenseKeys.cs` faylini oching.
4. `PublicKeyB64 = "..."` ichiga nusxalagan ochiq kalitni qo'ying.
5. Desktop ilovani qayta yig'ing (`1-SETUP-YASASH.bat`).

> Bu qadamni faqat 1 marta qilasiz. Keyin barcha mijozlarga shu bitta build tarqatiladi.

## Mijozdagi oqim
1. Mijoz Desktopni ochadi → **Faollashtirish oynasi** chiqadi.
2. Oynada **Qurilma ID** ko'rinadi (masalan `1A2B3C4D-5E6F7A8B`).
3. Mijoz uni nusxalab sizga (Telegram/telefon) yuboradi.
4. Siz Generatorda shu ID + muddat bilan kod yaratasiz va mijozga yuborasiz.
5. Mijoz kodni oynaga qo'yadi → **Faollashtirish** → tayyor.
6. Muddat tugaganda yana shu jarayon takrorlanadi (har safar yangi kod).

## Aloqa raqamini o'zgartirish
`ActivationWindow.xaml` ichidagi `TxtContact` matnini o'z Telegram/telefoningizga
moslang (hozir namuna: `@JESKO_admin  •  +998 90 000 00 00`).

## Himoya choralari
- **Soxta kod:** ECDSA imzo — yopiq kalitsiz imzo yasab bo'lmaydi.
- **Boshqa PC ga ko'chirish:** kod qurilma barmoq iziga bog'langan (MachineGuid + MAC + ...).
- **Vaqtni orqaga surish:** registry + 2 ta yashirin fayl orqali aniqlanadi (`Tampered`).
- **Kodni qayta kiritish/eskisini ishlatish:** muddati o'tgan kod qabul qilinmaydi.
