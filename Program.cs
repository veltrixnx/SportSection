using System.Globalization;
using System.IO;
using System.Text;

internal static class Program
{
    private static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine($"Довідник видів спорту: {PathTo("categories.txt")}");
        Console.WriteLine($"Вихованці: {PathTo("records.txt")}");
        Console.WriteLine($"Користувачі: {PathTo("users.txt")}");
        if (!LoadAllData(true)) { Console.WriteLine("Програму зупинено, щоб не втратити дані."); return; }
        CreateFirstAdmin();
        while (true)
        {
            Console.WriteLine("\n1 — Увійти");
            Console.WriteLine("2 — Зареєструватись");
            Console.WriteLine("0 — Вихід");
            Console.Write("Ваш вибір: ");
            string? choice = Console.ReadLine()?.Trim();
            if (choice == null) { if (hasUnsavedChanges) SaveAllData(); return; }
            if (choice == "0") { if (ConfirmExit()) return; continue; }
            if (choice == "2") Register();
            else if (choice == "1")
            {
                currentUser = Login();
                if (currentUser >= 0)
                {
                    Console.WriteLine($"Вітаємо, {fullNames[currentUser]}! Роль: {roles[currentUser]}.");
                    Run();
                    currentUser = -1;
                }
            }
            else Console.WriteLine("Помилка: виберіть 1, 2 або 0.");
        }
    }

    private static bool hasUnsavedChanges = false;

    // Шлях до файлів будується від папки запуску програми, а не поточної папки термінала.
    private static string PathTo(string name)
    {
        return Path.Combine(AppContext.BaseDirectory, name);
    }

    // Символи %, ; та переведення рядка екрануються, щоб не розділити поля запису.
    private static string EncodeField(string value)
    {
        return value.Replace("%", "%25").Replace(";", "%3B")
            .Replace("\r", "%0D").Replace("\n", "%0A");
    }

    private static string DecodeField(string value)
    {
        return value.Replace("%0A", "\n").Replace("%0D", "\r")
            .Replace("%3B", ";").Replace("%25", "%");
    }

    // Записуємо всі три тимчасові файли, перш ніж замінювати збережені версії.
    private static bool SaveAllData()
    {
        string[] categoryLines = new string[categoryCount];
        for (int i = 0; i < categoryCount; i++)
            categoryLines[i] = categoryIds[i] + ";" + EncodeField(categoryNames[i]) + ";" + categoryActive[i];

        string[] recordLines = new string[count];
        for (int i = 0; i < count; i++)
            recordLines[i] = ids[i] + ";" + EncodeField(names[i]) + ";" + birthYears[i] + ";" +
                sportIds[i] + ";" + EncodeField(ranks[i]) + ";" +
                joinedDates[i].ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) + ";" + trainings[i];

        string[] userLines = new string[userCount];
        for (int i = 0; i < userCount; i++)
            userLines[i] = userIds[i] + ";" + EncodeField(logins[i]) + ";" + hashes[i] + ";" +
                EncodeField(fullNames[i]) + ";" + EncodeField(roles[i]) + ";" + userActive[i];

        string suffix = ".tmp-" + Guid.NewGuid().ToString("N");
        string categoryTemp = PathTo("categories.txt") + suffix;
        string recordTemp = PathTo("records.txt") + suffix;
        string userTemp = PathTo("users.txt") + suffix;
        int replacedFiles = 0;
        try
        {
            File.WriteAllLines(categoryTemp, categoryLines, Encoding.UTF8);
            File.WriteAllLines(recordTemp, recordLines, Encoding.UTF8);
            File.WriteAllLines(userTemp, userLines, Encoding.UTF8);
            File.Move(categoryTemp, PathTo("categories.txt"), true);
            replacedFiles++;
            File.Move(recordTemp, PathTo("records.txt"), true);
            replacedFiles++;
            File.Move(userTemp, PathTo("users.txt"), true);
            replacedFiles++;
            hasUnsavedChanges = false;
            Console.WriteLine($"Збережено: видів спорту — {categoryCount}, вихованців — {count}, користувачів — {userCount}.");
            return true;
        }
        catch (FileNotFoundException e) { return ReportSaveError("Файл не знайдено", e.Message, replacedFiles); }
        catch (DirectoryNotFoundException e) { return ReportSaveError("Папку не знайдено", e.Message, replacedFiles); }
        catch (UnauthorizedAccessException e) { return ReportSaveError("Немає доступу до запису", e.Message, replacedFiles); }
        catch (IOException e) { return ReportSaveError("Помилка файлу; можливо, він відкритий іншою програмою", e.Message, replacedFiles); }
        catch (System.Security.SecurityException e) { return ReportSaveError("Недостатньо прав", e.Message, replacedFiles); }
        finally
        {
            DeleteTemporaryFile(categoryTemp);
            DeleteTemporaryFile(recordTemp);
            DeleteTemporaryFile(userTemp);
        }
    }

    private static bool ReportSaveError(string reason, string details, int replacedFiles)
    {
        Console.WriteLine($"Не вдалося зберегти дані: {reason}. {details}");
        Console.WriteLine("Незбережені зміни залишилися в пам'яті.");
        if (replacedFiles > 0) Console.WriteLine("Увага: окремі файли могли змінитися. Спробуйте зберегти ще раз.");
        return false;
    }

    private static void DeleteTemporaryFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (UnauthorizedAccessException e) { Console.WriteLine($"Не вдалося видалити тимчасовий файл: {e.Message}"); }
        catch (IOException e) { Console.WriteLine($"Не вдалося видалити тимчасовий файл: {e.Message}"); }
        catch (System.Security.SecurityException e) { Console.WriteLine($"Не вдалося видалити тимчасовий файл: {e.Message}"); }
    }

    // Відсутній файл — нормальний перший запуск; помилка доступу — інша ситуація.
    private static bool ReadDataFile(string name, out string[] lines, out bool exists)
    {
        lines = new string[0];
        exists = false;
        try
        {
            lines = File.ReadAllLines(PathTo(name), Encoding.UTF8);
            exists = true;
            return true;
        }
        catch (FileNotFoundException)
        {
            Console.WriteLine($"Файл {name} не знайдено: починаємо з порожнього сховища.");
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            Console.WriteLine($"Папку файлу {name} не знайдено.");
            return false;
        }
        catch (UnauthorizedAccessException e) { Console.WriteLine($"Немає доступу до {name}: {e.Message}"); return false; }
        catch (IOException e) { Console.WriteLine($"Не вдалося прочитати {name}: {e.Message}. Можливо, файл зайнятий іншою програмою."); return false; }
        catch (System.Security.SecurityException e) { Console.WriteLine($"Недостатньо прав для читання {name}: {e.Message}"); return false; }
    }

    // Спочатку читаємо всі файли та перевіряємо рядки у тимчасових масивах.
    // Якщо читання перерване, поточні дані не замінюються.
    private static bool LoadAllData(bool startup = false)
    {
        if (!ReadDataFile("categories.txt", out string[] categoryLines, out _) ||
            !ReadDataFile("records.txt", out string[] recordLines, out _) ||
            !ReadDataFile("users.txt", out string[] userLines, out bool usersFileExists)) return false;

        int[] loadedCategoryIds = new int[SportCapacity];
        string[] loadedCategoryNames = new string[SportCapacity];
        bool[] loadedCategoryActive = new bool[SportCapacity];
        int loadedCategoryCount = 0, maxCategoryId = 0, badCategories = 0;
        for (int i = 0; i < categoryLines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(categoryLines[i])) continue;
            if (loadedCategoryCount == SportCapacity) { Console.WriteLine("Довідник перевищує місткість; завантаження скасовано, файли не змінено."); return false; }
            string[] parts = categoryLines[i].Split(';');
            if (parts.Length != 3 || !int.TryParse(parts[0], out int id) || id < 1 || id == int.MaxValue ||
                !bool.TryParse(parts[2], out bool active) || string.IsNullOrWhiteSpace(DecodeField(parts[1])))
            { badCategories++; continue; }
            bool duplicate = false;
            for (int j = 0; j < loadedCategoryCount; j++)
                if (loadedCategoryIds[j] == id || string.Equals(loadedCategoryNames[j], DecodeField(parts[1]), StringComparison.OrdinalIgnoreCase)) duplicate = true;
            if (duplicate) { badCategories++; continue; }
            loadedCategoryIds[loadedCategoryCount] = id;
            loadedCategoryNames[loadedCategoryCount] = DecodeField(parts[1]);
            loadedCategoryActive[loadedCategoryCount] = active;
            loadedCategoryCount++;
            if (id > maxCategoryId) maxCategoryId = id;
        }

        int[] loadedIds = new int[Capacity];
        string[] loadedNames = new string[Capacity];
        int[] loadedBirthYears = new int[Capacity];
        int[] loadedSportIds = new int[Capacity];
        string[] loadedRanks = new string[Capacity];
        DateTime[] loadedDates = new DateTime[Capacity];
        int[] loadedTrainings = new int[Capacity];
        int loadedCount = 0, maxId = 0, badRecords = 0;
        for (int i = 0; i < recordLines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(recordLines[i])) continue;
            if (loadedCount == Capacity) { Console.WriteLine("Файл вихованців перевищує місткість; завантаження скасовано, файли не змінено."); return false; }
            string[] parts = recordLines[i].Split(';');
            if (parts.Length != 7 || !int.TryParse(parts[0], out int id) || id < 1 || id == int.MaxValue ||
                !int.TryParse(parts[2], out int year) || year < 1900 || year > DateTime.Today.Year ||
                !int.TryParse(parts[3], out int sportId) ||
                !DateTime.TryParseExact(parts[5], "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date) ||
                date.Date > DateTime.Today || date.Year < year || !int.TryParse(parts[6], out int trainingCount) ||
                trainingCount < 0 || trainingCount > 28 || !LooksLikeName(DecodeField(parts[1])) ||
                DecodeField(parts[4]).Length < 2)
            { badRecords++; continue; }
            bool foundCategory = false, duplicate = false;
            for (int j = 0; j < loadedCategoryCount; j++) if (loadedCategoryIds[j] == sportId) foundCategory = true;
            for (int j = 0; j < loadedCount; j++) if (loadedIds[j] == id) duplicate = true;
            if (!foundCategory)
            {
                Console.WriteLine($"Не знайдено вид спорту з кодом {sportId} для вихованця №{id}. Завантаження скасовано, щоб не втратити дані.");
                return false;
            }
            if (duplicate) { badRecords++; continue; }
            loadedIds[loadedCount] = id;
            loadedNames[loadedCount] = DecodeField(parts[1]);
            loadedBirthYears[loadedCount] = year;
            loadedSportIds[loadedCount] = sportId;
            loadedRanks[loadedCount] = DecodeField(parts[4]);
            loadedDates[loadedCount] = date;
            loadedTrainings[loadedCount] = trainingCount;
            loadedCount++;
            if (id > maxId) maxId = id;
        }

        int[] loadedUserIds = new int[UserCapacity];
        string[] loadedLogins = new string[UserCapacity];
        int[] loadedHashes = new int[UserCapacity];
        string[] loadedFullNames = new string[UserCapacity];
        string[] loadedRoles = new string[UserCapacity];
        bool[] loadedUserActive = new bool[UserCapacity];
        int loadedUserCount = 0, maxUserId = 0, badUsers = 0;
        for (int i = 0; i < userLines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(userLines[i])) continue;
            if (loadedUserCount == UserCapacity) { Console.WriteLine("Файл користувачів перевищує місткість; завантаження скасовано, файли не змінено."); return false; }
            string[] parts = userLines[i].Split(';');
            if (parts.Length != 6 || !int.TryParse(parts[0], out int id) || id < 1 || id == int.MaxValue ||
                !int.TryParse(parts[2], out int hash) || !bool.TryParse(parts[5], out bool active))
            { badUsers++; continue; }
            string login = DecodeField(parts[1]), name = DecodeField(parts[3]), role = DecodeField(parts[4]);
            if (login.Length < 3 || login.Length > 20 || !LooksLikeName(name) ||
                (role != "адміністратор" && role != "користувач")) { badUsers++; continue; }
            bool duplicate = false;
            for (int j = 0; j < loadedUserCount; j++)
                if (loadedUserIds[j] == id || string.Equals(loadedLogins[j], login, StringComparison.OrdinalIgnoreCase)) duplicate = true;
            if (duplicate) { badUsers++; continue; }
            loadedUserIds[loadedUserCount] = id;
            loadedLogins[loadedUserCount] = login;
            loadedHashes[loadedUserCount] = hash;
            loadedFullNames[loadedUserCount] = name;
            loadedRoles[loadedUserCount] = role;
            loadedUserActive[loadedUserCount] = active;
            loadedUserCount++;
            if (id > maxUserId) maxUserId = id;
        }
        bool hasActiveAdmin = false;
        for (int i = 0; i < loadedUserCount; i++)
            if (loadedUserActive[i] && loadedRoles[i] == "адміністратор") hasActiveAdmin = true;
        if (!hasActiveAdmin && (usersFileExists || loadedUserCount > 0 || badUsers > 0 || !startup))
        {
            Console.WriteLine("Немає активного адміністратора у файлі користувачів; завантаження скасовано, дані не замінено.");
            return false;
        }

        categoryIds = loadedCategoryIds; categoryNames = loadedCategoryNames; categoryActive = loadedCategoryActive;
        categoryCount = loadedCategoryCount; nextCategoryId = maxCategoryId + 1;
        ids = loadedIds; names = loadedNames; birthYears = loadedBirthYears; sportIds = loadedSportIds;
        ranks = loadedRanks; joinedDates = loadedDates; trainings = loadedTrainings;
        count = loadedCount; nextId = maxId + 1;
        userIds = loadedUserIds; logins = loadedLogins; hashes = loadedHashes; fullNames = loadedFullNames;
        roles = loadedRoles; userActive = loadedUserActive; userCount = loadedUserCount; nextUserId = maxUserId + 1;
        hasUnsavedChanges = false;
        Console.WriteLine($"Завантажено: видів спорту — {categoryCount}, вихованців — {count}, користувачів — {userCount}.");
        if (badCategories + badRecords + badUsers > 0)
            Console.WriteLine($"Пропущено пошкоджених рядків: видів спорту — {badCategories}, вихованців — {badRecords}, користувачів — {badUsers}.");
        return true;
    }

    private static void SaveFromMenu()
    {
        if (!RequireAdmin()) return;
        SaveAllData();
    }

    private static bool LoadFromMenu()
    {
        if (!RequireAdmin()) return false;
        if (hasUnsavedChanges)
        {
            Console.Write("Є незбережені зміни. Відкинути їх і завантажити файли? (так/ні): ");
            if (!string.Equals(Console.ReadLine()?.Trim(), "так", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Завантаження скасовано.");
                return false;
            }
        }
        if (!LoadAllData()) return false;
        Console.WriteLine("Для безпеки увійдіть знову після завантаження.");
        return true;
    }

    private static bool ConfirmExit()
    {
        if (!hasUnsavedChanges) return true;
        while (true)
        {
            Console.Write("Є незбережені зміни. Зберегти перед виходом? (так/ні/скасувати): ");
            string? answer = Console.ReadLine()?.Trim();
            if (answer == null)
            {
                Console.WriteLine("Введення завершено. Намагаємося зберегти дані.");
                SaveAllData();
                return true;
            }
            if (string.Equals(answer, "так", StringComparison.OrdinalIgnoreCase)) return SaveAllData();
            if (string.Equals(answer, "ні", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(answer, "скасувати", StringComparison.OrdinalIgnoreCase)) return false;
            Console.WriteLine("Введіть так, ні або скасувати.");
        }
    }

    private const int UserCapacity = 20;
    private static int[] userIds = new int[UserCapacity];
    private static string[] logins = new string[UserCapacity];
    private static int[] hashes = new int[UserCapacity];
    private static string[] fullNames = new string[UserCapacity];
    private static string[] roles = new string[UserCapacity];
    private static bool[] userActive = new bool[UserCapacity];
    private static int userCount = 0;
    private static int nextUserId = 1;
    private static int currentUser = -1;

    private static void CreateFirstAdmin()
    {
        if (userCount != 0) return;
        userIds[userCount] = nextUserId++;
        logins[userCount] = "veltrixnx";
        hashes[userCount] = PasswordHash("pqlamzcfthn");
        fullNames[userCount] = "Veltrixnx";
        roles[userCount] = "адміністратор";
        userActive[userCount] = true;
        userCount++;
        hasUnsavedChanges = true;
        Console.WriteLine("Навчальний адміністратор: логін veltrixnx, пароль pqlamzcfthn.");
    }

    // Приклад із методички: навчальний відбиток, не криптографічний захист.
    private static int PasswordHash(string password)
    {
        int hash = 7;
        unchecked
        {
            for (int i = 0; i < password.Length; i++)
            {
                hash = hash * 31 + (int)password[i];
            }
        }
        return hash;
    }

    // ReadKey(true) приховує символи; Backspace прибирає одну зірочку.
    private static bool ReadPassword(string prompt, out string password)
    {
        password = "";
        Console.Write(prompt);
        try
        {
            while (true)
            {
                ConsoleKeyInfo key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    return true;
                }
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (password.Length > 0)
                    {
                        password = password.Substring(0, password.Length - 1);
                        Console.Write("\b \b");
                    }
                    continue;
                }
                if (key.Key == ConsoleKey.Escape)
                {
                    Console.WriteLine();
                    password = "";
                    return false;
                }
                if (char.IsControl(key.KeyChar)) continue;
                password += key.KeyChar;
                Console.Write("*");
            }
        }
        catch (InvalidOperationException)
        {
            Console.WriteLine("\nПароль можна ввести в інтерактивній консолі.");
            password = "";
            return false;
        }
        catch (System.IO.IOException)
        {
            Console.WriteLine("\nВведення пароля перервано.");
            password = "";
            return false;
        }
    }

    private static bool ReadUserText(string prompt, int minLength, int maxLength, out string value, bool isName = false)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();
            if (input == null) { value = ""; return false; }
            value = Normalize(input);
            if (value.Length < minLength || value.Length > maxLength)
            {
                Console.WriteLine($"Введіть від {minLength} до {maxLength} символів.");
                continue;
            }
            if (isName && !LooksLikeName(value))
            {
                Console.WriteLine("Введіть щонайменше дві літери; дозволені літери, пробіли, дефіс і апостроф.");
                continue;
            }
            return true;
        }
    }

    private static bool Register()
    {
        if (nextUserId == int.MaxValue)
        {
            Console.WriteLine("Новий номер користувача недоступний.");
            return false;
        }
        if (userCount >= UserCapacity)
        {
            Console.WriteLine("Більше користувачів додати не можна.");
            return false;
        }
        if (!ReadUserText("Логін (3–20 символів): ", 3, 20, out string login)) return false;
        for (int i = 0; i < userCount; i++)
        {
            if (string.Equals(logins[i], login, StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Такий логін уже зайнятий.");
                return false;
            }
        }
        if (!ReadPassword("Пароль (щонайменше 4 символи; Esc — скасувати): ", out string password)) return false;
        if (password.Length < 4)
        {
            Console.WriteLine("Пароль закороткий.");
            return false;
        }
        if (!ReadUserText("Прізвище та ім'я (2–40 символів): ", 2, 40, out string name, true)) return false;
        userIds[userCount] = nextUserId++;
        logins[userCount] = login;
        hashes[userCount] = PasswordHash(password);
        fullNames[userCount] = name;
        roles[userCount] = "користувач";
        userActive[userCount] = true;
        userCount++;
        hasUnsavedChanges = true;
        Console.WriteLine($"Користувача {login} створено. Тепер увійдіть у програму.");
        return true;
    }

    private static int Login()
    {
        if (!ReadUserText("Логін: ", 1, 20, out string login)) return -1;
        if (!ReadPassword("Пароль (Esc — скасувати): ", out string password)) return -1;
        int hash = PasswordHash(password);
        for (int i = 0; i < userCount; i++)
        {
            if (string.Equals(logins[i], login, StringComparison.OrdinalIgnoreCase) &&
                hashes[i] == hash && userActive[i]) return i;
        }
        Console.WriteLine("Неправильний логін або пароль.");
        return -1;
    }

    private static bool IsSignedIn()
    {
        return currentUser >= 0 && currentUser < userCount && userActive[currentUser];
    }

    private static bool RequireLogin()
    {
        if (IsSignedIn()) return true;
        Console.WriteLine("Спочатку увійдіть у програму.");
        return false;
    }

    private static bool RequireAdmin()
    {
        if (IsSignedIn() && roles[currentUser] == "адміністратор") return true;
        Console.WriteLine("Доступ заборонено: потрібна роль адміністратора.");
        return false;
    }

    private static void ChangePassword()
    {
        if (!IsSignedIn()) { Console.WriteLine("Спочатку увійдіть у програму."); return; }
        if (!ReadPassword("Поточний пароль: ", out string current)) return;
        if (PasswordHash(current) != hashes[currentUser])
        {
            Console.WriteLine("Неправильний поточний пароль.");
            return;
        }
        if (!ReadPassword("Новий пароль: ", out string next)) return;
        if (next.Length < 4) { Console.WriteLine("Пароль закороткий."); return; }
        if (!ReadPassword("Повторіть новий пароль: ", out string repeated)) return;
        if (next != repeated) { Console.WriteLine("Нові паролі не збігаються."); return; }
        hashes[currentUser] = PasswordHash(next);
        hasUnsavedChanges = true;
        Console.WriteLine("Пароль змінено.");
    }

    // Пара char у UTF-16 може представляти одну кодову позицію Unicode.
    private static void AnalyzeText()
    {
        if (!IsSignedIn()) { Console.WriteLine("Спочатку увійдіть у програму."); return; }
        Console.Write("Введіть текст для досліду: ");
        string? text = Console.ReadLine();
        if (text == null) return;
        Console.WriteLine("Символ  Код Unicode  Байтів UTF-8");
        int symbols = 0;
        for (int i = 0; i < text.Length; i++)
        {
            int length = char.IsSurrogatePair(text, i) ? 2 : 1;
            bool invalid = length == 1 && char.IsSurrogate(text[i]);
            string symbol = invalid ? "\uFFFD" : text.Substring(i, length);
            int code = invalid ? 0xFFFD : length == 2 ? char.ConvertToUtf32(text, i) : text[i];
            string shown = symbol == " " ? "(пробіл)" : symbol;
            Console.WriteLine($"{shown,-9} U+{code:X4} ({code})  {Encoding.UTF8.GetByteCount(symbol)}");
            symbols++;
            i += length - 1;
        }
        Console.WriteLine($"Символів (кодових позицій): {symbols}; байтів UTF-8: {Encoding.UTF8.GetByteCount(text)}.");
    }

    private const int Capacity = 100;
    private const int SportCapacity = 20;
    // Довідник видів спорту: один індекс відповідає одній позиції.
    private static int[] categoryIds = new int[SportCapacity];
    private static string[] categoryNames = new string[SportCapacity];
    private static bool[] categoryActive = new bool[SportCapacity];
    private static int categoryCount;
    private static int nextCategoryId = 1;
    // Дані зберігаються між входами, доки програма запущена.
    private static int[] ids = new int[Capacity];
    private static string[] names = new string[Capacity];
    private static int[] birthYears = new int[Capacity];
    private static int[] sportIds = new int[Capacity];
    private static string[] ranks = new string[Capacity];
    private static DateTime[] joinedDates = new DateTime[Capacity];
    private static int[] trainings = new int[Capacity];
    private static int count = 0;
    private static int nextId = 1;

    private static void Run()
    {
        if (!IsSignedIn()) { Console.WriteLine("Спочатку увійдіть у програму."); return; }
        Console.OutputEncoding = Encoding.UTF8;

        while (true)
        {
            ShowMenu();
            string? choice = Console.ReadLine();
            if (choice == null || choice.Trim() == "0")
            {
                Console.WriteLine("Вихід з облікового запису.");
                return;
            }

            switch (choice.Trim())
            {
                case "1":
                    ShowAthletes(ids, names, birthYears, sportIds, ranks, joinedDates, trainings, count);
                    break;
                case "2":
                    AddAthlete(ids, names, birthYears, sportIds, ranks, joinedDates, trainings, ref count, ref nextId);
                    break;
                case "3":
                    SearchAthletes(ids, names, birthYears, sportIds, ranks, joinedDates, trainings, count);
                    break;
                case "4":
                    EditAthlete(ids, names, birthYears, sportIds, ranks, joinedDates, trainings, count);
                    break;
                case "5":
                    DeleteAthlete(ids, names, birthYears, sportIds, ranks, joinedDates, trainings, ref count);
                    break;
                case "6":
                    ShowCrossTable(sportIds, joinedDates, trainings, count);
                    break;
                case "10":
                    AddExamples(ids, names, birthYears, sportIds, ranks, joinedDates, trainings, ref count, ref nextId);
                    break;
                case "12":
                    ShowSummary(ids, birthYears, trainings, count);
                    break;
                case "11":
                    ShowCategoriesMenu();
                    break;
                case "13": ChangePassword(); break;
                case "14": AnalyzeText(); break;
                case "7": SaveFromMenu(); break;
                case "8": if (LoadFromMenu()) return; break;
                case "9":
                    ShowCsvMenu();
                    break;
                default:
                    Console.WriteLine("Помилка: виберіть наявний пункт меню.");
                    break;
            }
        }
    }

    private const char CsvSeparator = ';';
    private const int CsvFieldCount = 8;

    // Лапки всередині значення подвоюємо, а потім обрамляємо все поле.
    private static string CsvEscape(string? value)
    {
        if (value == null) return "";
        if (!value.Contains(CsvSeparator) && !value.Contains('"') &&
            !value.Contains('\n') && !value.Contains('\r')) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static void ShowCsvMenu()
    {
        if (!RequireAdmin()) return;
        while (true)
        {
            Console.WriteLine("\nОБМІН CSV");
            Console.WriteLine("1 — Експорт");
            Console.WriteLine("2 — Імпорт");
            Console.WriteLine("0 — Назад");
            Console.Write("Ваш вибір: ");
            string? choice = Console.ReadLine()?.Trim();
            if (choice == null || choice == "0") return;
            if (choice == "1") ExportCsv();
            else if (choice == "2") ImportCsv();
            else Console.WriteLine("Помилка: виберіть 1, 2 або 0.");
        }
    }

    // Порожній ввід означає файл у папці запуску; відносний шлях також рахується від неї.
    private static bool ReadCsvPath(out string path)
    {
        path = "";
        Console.Write("Шлях до CSV (Enter — records.csv): ");
        string? input = Console.ReadLine();
        if (input == null) return false;
        input = input.Trim();
        try
        {
            path = input.Length == 0 ? PathTo("records.csv") :
                Path.GetFullPath(Path.IsPathRooted(input) ? input : PathTo(input));
            return true;
        }
        catch (ArgumentException e) { Console.WriteLine($"Некоректний шлях: {e.Message}"); return false; }
        catch (NotSupportedException e) { Console.WriteLine($"Шлях не підтримується: {e.Message}"); return false; }
        catch (PathTooLongException e) { Console.WriteLine($"Шлях занадто довгий: {e.Message}"); return false; }
        catch (System.Security.SecurityException e) { Console.WriteLine($"Немає доступу до шляху: {e.Message}"); return false; }
    }

    private static void ExportCsv()
    {
        if (!RequireAdmin()) return;
        if (!ReadCsvPath(out string path)) return;
        // CSV не повинен замінювати жоден із трьох робочих файлів програми.
        StringComparison pathComparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(path, Path.GetFullPath(PathTo("categories.txt")), pathComparison) ||
            string.Equals(path, Path.GetFullPath(PathTo("records.txt")), pathComparison) ||
            string.Equals(path, Path.GetFullPath(PathTo("users.txt")), pathComparison))
        {
            Console.WriteLine("Експорт скасовано: виберіть окремий CSV-файл, а не файл даних програми.");
            return;
        }
        bool overwrite = File.Exists(path);
        if (overwrite)
        {
            Console.Write("Файл уже існує. Перезаписати? (так/ні): ");
            if (!string.Equals(Console.ReadLine()?.Trim(), "так", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Експорт скасовано; файл не змінено.");
                return;
            }
        }
        string[] lines = new string[count + 1];
        lines[0] = string.Join(CsvSeparator.ToString(), "Номер", "Прізвище та ім'я", "Рік народження",
            "Код виду спорту", "Вид спорту", "Розряд", "Дата вступу", "Тренувань на тиждень");
        for (int i = 0; i < count; i++)
        {
            lines[i + 1] = string.Join(CsvSeparator.ToString(),
                ids[i].ToString(CultureInfo.InvariantCulture), CsvEscape(names[i]),
                birthYears[i].ToString(CultureInfo.InvariantCulture),
                sportIds[i].ToString(CultureInfo.InvariantCulture), CsvEscape(CategoryName(sportIds[i])),
                CsvEscape(ranks[i]), joinedDates[i].ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
                trainings[i].ToString(CultureInfo.InvariantCulture));
        }
        string temporaryPath = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            // BOM допомагає Excel правильно відкрити український текст у UTF-8.
            File.WriteAllLines(temporaryPath, lines, new UTF8Encoding(true));
            File.Move(temporaryPath, path, overwrite);
            Console.WriteLine($"Вивантажено записів: {count}. Файл: {path}");
        }
        catch (FileNotFoundException e) { Console.WriteLine($"Файл не знайдено: {e.Message}"); }
        catch (DirectoryNotFoundException e) { Console.WriteLine($"Папку для CSV не знайдено: {e.Message}"); }
        catch (UnauthorizedAccessException e) { Console.WriteLine($"Немає прав на запис CSV: {e.Message}"); }
        catch (IOException e) { Console.WriteLine($"Не вдалося записати CSV: {e.Message}. Можливо, файл відкритий іншою програмою."); }
        catch (System.Security.SecurityException e) { Console.WriteLine($"Недостатньо прав для експорту: {e.Message}"); }
        catch (ArgumentException e) { Console.WriteLine($"Некоректний шлях CSV: {e.Message}"); }
        catch (NotSupportedException e) { Console.WriteLine($"Шлях CSV не підтримується: {e.Message}"); }
        finally { DeleteTemporaryFile(temporaryPath); }
    }

    private static void AddCsvField(string[] fields, ref int fieldCount, StringBuilder value)
    {
        if (fieldCount < fields.Length) fields[fieldCount] = value.ToString();
        fieldCount++;
        value.Clear();
    }

    private static bool IsCsvHeader(string[] fields, int fieldCount)
    {
        if (fieldCount != CsvFieldCount) return false;
        string[] headings = { "Номер", "Прізвище та ім'я", "Рік народження", "Код виду спорту",
            "Вид спорту", "Розряд", "Дата вступу", "Тренувань на тиждень" };
        for (int i = 0; i < headings.Length; i++)
            if (!string.Equals(fields[i].Trim(), headings[i], StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    // Читаємо один CSV-запис, у тому числі поля з лапками і переносами рядка.
    private static bool ReadCsvRecord(StreamReader reader, out string[] fields, out int fieldCount,
        out string error, out bool multiline, ref int lineNumber, out int startLine)
    {
        fields = new string[CsvFieldCount];
        fieldCount = 0;
        error = "";
        multiline = false;
        startLine = lineNumber;
        StringBuilder value = new StringBuilder();
        bool inQuotes = false, afterQuote = false, fieldStarted = false, sawAny = false;
        while (true)
        {
            int next = reader.Read();
            if (next < 0)
            {
                if (!sawAny && fieldCount == 0) return false;
                // Незакрита лапка поглинає решту файлу навіть за попередньої помилки.
                if (inQuotes) error = "незакриті лапки";
                AddCsvField(fields, ref fieldCount, value);
                return true;
            }
            sawAny = true;
            char c = (char)next;
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (reader.Peek() == '"') { reader.Read(); value.Append('"'); }
                    else { inQuotes = false; afterQuote = true; }
                }
                else if (c == '\r')
                {
                    multiline = true;
                    value.Append(c);
                    if (reader.Peek() == '\n') { reader.Read(); value.Append('\n'); }
                    lineNumber++;
                }
                else
                {
                    value.Append(c);
                    if (c == '\n') { multiline = true; lineNumber++; }
                }
                continue;
            }
            if (c == CsvSeparator)
            {
                AddCsvField(fields, ref fieldCount, value);
                fieldStarted = false;
                afterQuote = false;
                continue;
            }
            if (c == '\n' || c == '\r')
            {
                if (c == '\r' && reader.Peek() == '\n') reader.Read();
                lineNumber++;
                AddCsvField(fields, ref fieldCount, value);
                return true;
            }
            if (afterQuote)
            {
                if (error.Length == 0) error = "символ після закривальної лапки";
                continue;
            }
            if (c == '"')
            {
                if (!fieldStarted) { inQuotes = true; fieldStarted = true; }
                else if (error.Length == 0) error = "лапка всередині поля без обрамлення";
                continue;
            }
            value.Append(c);
            fieldStarted = true;
        }
    }

    private static void ImportCsv()
    {
        if (!RequireAdmin()) return;
        Console.WriteLine("1 — Додати до наявних записів");
        Console.WriteLine("2 — Замінити всі записи");
        Console.WriteLine("0 — Скасувати");
        string? mode;
        while (true)
        {
            Console.Write("Режим імпорту: ");
            mode = Console.ReadLine()?.Trim();
            if (mode == null || mode == "0") return;
            if (mode == "1" || mode == "2") break;
            Console.WriteLine("Помилка: виберіть 1, 2 або 0.");
        }
        if (!ReadCsvPath(out string path)) return;
        bool append = mode == "1";
        int[] importedIds = new int[Capacity];
        string[] importedNames = new string[Capacity];
        int[] importedYears = new int[Capacity];
        int[] importedSportIds = new int[Capacity];
        string[] importedRanks = new string[Capacity];
        DateTime[] importedDates = new DateTime[Capacity];
        int[] importedTrainings = new int[Capacity];
        int read = 0, accepted = 0, rejected = 0, overflow = 0;
        int maxId = 0;
        bool firstRecord = true, incompleteCsv = false;
        try
        {
            using (StreamReader reader = new StreamReader(path, Encoding.UTF8, true))
            {
                int lineNumber = 1;
                while (ReadCsvRecord(reader, out string[] fields, out int fieldCount,
                           out string error, out bool multiline, ref lineNumber, out int startLine))
                {
                    if (fieldCount == 1 && error.Length == 0 && string.IsNullOrWhiteSpace(fields[0])) continue;
                    if (firstRecord)
                    {
                        firstRecord = false;
                        if (error.Length == 0 && IsCsvHeader(fields, fieldCount))
                        {
                            Console.WriteLine($"Рядок {startLine}: пропущено заголовок.");
                            continue;
                        }
                    }
                    read++;
                    string reason = error;
                    if (error == "незакриті лапки" ||
                        (multiline && (error.Length > 0 || fieldCount != CsvFieldCount))) incompleteCsv = true;
                    int id = 0, year = 0, sportId = 0, trainingCount = 0;
                    DateTime date = default;
                    string name = "", rank = "";
                    if (reason.Length == 0 && fieldCount != CsvFieldCount)
                        reason = $"полів {fieldCount} замість {CsvFieldCount}";
                    if (reason.Length == 0 && (!int.TryParse(fields[0], out id) || id < 1 || id == int.MaxValue))
                        reason = "номер вихованця має бути додатним цілим числом";
                    if (reason.Length == 0)
                    {
                        name = Normalize(fields[1]);
                        if (!LooksLikeName(name)) reason = "неправильне прізвище або ім'я";
                    }
                    if (reason.Length == 0 && (!int.TryParse(fields[2], out year) || year < 1900 || year > DateTime.Today.Year))
                        reason = "неправильний рік народження";
                    if (reason.Length == 0 && !int.TryParse(fields[3], out sportId))
                        reason = "код виду спорту не є цілим числом";
                    if (reason.Length == 0)
                    {
                        int category = CategoryIndex(sportId);
                        if (category < 0) reason = "вид спорту з таким кодом відсутній у довіднику";
                        else if (!string.Equals(Normalize(fields[4]), Normalize(categoryNames[category]), StringComparison.OrdinalIgnoreCase))
                            reason = "назва виду спорту не відповідає коду в довіднику";
                    }
                    if (reason.Length == 0)
                    {
                        rank = Normalize(fields[5]);
                        if (rank.Length < 2) reason = "розряд має містити щонайменше два символи";
                    }
                    if (reason.Length == 0 && (!DateTime.TryParseExact(fields[6].Trim(), "dd.MM.yyyy",
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out date) ||
                        date.Date > DateTime.Today || date.Year < year))
                        reason = "неправильна дата вступу";
                    if (reason.Length == 0 && (!int.TryParse(fields[7], out trainingCount) || trainingCount < 0 || trainingCount > 28))
                        reason = "кількість тренувань має бути цілим числом від 0 до 28";
                    if (reason.Length == 0 && append && FindIndexById(ids, count, id) >= 0)
                        reason = "номер уже є у сховищі";
                    if (reason.Length == 0)
                    {
                        for (int i = 0; i < accepted; i++)
                            if (importedIds[i] == id) { reason = "номер повторюється в CSV"; break; }
                    }
                    if (reason.Length == 0 && accepted >= Capacity - (append ? count : 0))
                    {
                        reason = "немає вільного місця у сховищі";
                        overflow++;
                    }
                    if (reason.Length > 0)
                    {
                        rejected++;
                        Console.WriteLine($"Рядок {startLine}: {reason}.");
                        continue;
                    }
                    importedIds[accepted] = id;
                    importedNames[accepted] = name;
                    importedYears[accepted] = year;
                    importedSportIds[accepted] = sportId;
                    importedRanks[accepted] = rank;
                    importedDates[accepted] = date;
                    importedTrainings[accepted] = trainingCount;
                    accepted++;
                    if (id > maxId) maxId = id;
                }
            }
        }
        catch (FileNotFoundException e) { Console.WriteLine($"CSV-файл не знайдено: {e.Message}"); return; }
        catch (DirectoryNotFoundException e) { Console.WriteLine($"Папку CSV не знайдено: {e.Message}"); return; }
        catch (UnauthorizedAccessException e) { Console.WriteLine($"Немає прав на читання CSV: {e.Message}"); return; }
        catch (IOException e) { Console.WriteLine($"Не вдалося прочитати CSV: {e.Message}. Можливо, файл відкритий іншою програмою."); return; }
        catch (System.Security.SecurityException e) { Console.WriteLine($"Недостатньо прав для імпорту: {e.Message}"); return; }
        catch (ArgumentException e) { Console.WriteLine($"Некоректний шлях CSV: {e.Message}"); return; }
        catch (NotSupportedException e) { Console.WriteLine($"Шлях CSV не підтримується: {e.Message}"); return; }

        if (incompleteCsv)
        {
            Console.WriteLine($"До помилки прочитано записів: {read}, з них придатних: {accepted}, відкинутих: {rejected}.");
            Console.WriteLine("Імпорт скасовано: через помилку в багаторядковому CSV-записі межі записів можуть бути невідомі. Поточні дані не змінено.");
            return;
        }
        Console.WriteLine($"Прочитано записів: {read}. Прийнято: {accepted}. Відкинуто: {rejected}.");
        Console.WriteLine($"Не помістилося через обмеження місткості: {overflow}.");
        if (accepted == 0)
        {
            Console.WriteLine("Немає придатних записів; поточні дані не змінено.");
            return;
        }
        // Дані замінюємо або додаємо лише після успішного читання всього файлу.
        if (!append) count = 0;
        for (int i = 0; i < accepted; i++)
        {
            ids[count] = importedIds[i]; names[count] = importedNames[i]; birthYears[count] = importedYears[i];
            sportIds[count] = importedSportIds[i]; ranks[count] = importedRanks[i];
            joinedDates[count] = importedDates[i]; trainings[count] = importedTrainings[i];
            count++;
        }
        if (maxId >= nextId) nextId = maxId + 1;
        hasUnsavedChanges = true;
        Console.WriteLine("Імпорт завершено. Збережіть зміни пунктом 7 або під час виходу.");
    }

    private static void ShowMenu()
    {
        Console.WriteLine("\n=== СПОРТИВНА СЕКЦІЯ ===");
        Console.WriteLine("1 — Показати всіх вихованців");
        Console.WriteLine("3 — Знайти запис          6 — Зведена таблиця");
        Console.WriteLine("12 — Підсумки");
        if (IsSignedIn() && roles[currentUser] == "адміністратор")
        {
            Console.WriteLine("2 — Додати вихованця      4 — Змінити запис");
            Console.WriteLine("5 — Видалити запис        10 — Додати 6 готових записів");
            Console.WriteLine("11 — Довідник видів спорту");
            Console.WriteLine("7 — Зберегти у файл       8 — Завантажити з файлу");
            Console.WriteLine("9 — Експорт та імпорт CSV");
        }
        Console.WriteLine("13 — Змінити пароль       14 — Дослідити символи");
        Console.WriteLine("0 — Вийти до входу");
        Console.Write("Ваш вибір: ");
    }

    // Позицію довідника шукаємо за кодом, а не за її індексом у масивах.
    private static int CategoryIndex(int id)
    {
        for (int i = 0; i < categoryCount; i++)
        {
            if (categoryIds[i] == id) return i;
        }
        return -1;
    }

    private static string CategoryName(int id)
    {
        int index = CategoryIndex(id);
        return index < 0 ? "(невідома)" : categoryNames[index];
    }

    private static bool HasActiveCategory()
    {
        for (int i = 0; i < categoryCount; i++)
        {
            if (categoryActive[i]) return true;
        }
        return false;
    }

    private static void ShowCategoriesMenu()
    {
        if (!RequireAdmin()) return;
        while (true)
        {
            Console.WriteLine("\nДОВІДНИК ВИДІВ СПОРТУ");
            Console.WriteLine("1 — Показати всі види спорту");
            Console.WriteLine("2 — Додати вид спорту");
            Console.WriteLine("3 — Вимкнути вид спорту");
            Console.WriteLine("0 — Повернутися до основного меню");
            Console.Write("Ваш вибір: ");
            string? choice = Console.ReadLine()?.Trim();
            if (choice == null || choice == "0") return;
            switch (choice)
            {
                case "1": ShowCategories(false); break;
                case "2": AddCategory(); break;
                case "3": DeactivateCategory(); break;
                default: Console.WriteLine("Помилка: виберіть 1, 2, 3 або 0."); break;
            }
        }
    }

    private static void ShowCategories(bool onlyActive)
    {
        if (categoryCount == 0)
        {
            Console.WriteLine("Довідник видів спорту порожній.");
            return;
        }
        bool found = false;
        for (int i = 0; i < categoryCount; i++)
        {
            if (onlyActive && !categoryActive[i]) continue;
            if (!found) Console.WriteLine($"Код  {Fit("Назва", 26)}  Стан");
            string state = categoryActive[i] ? "активний" : "вимкнений";
            Console.WriteLine($"{categoryIds[i],3}  {Fit(categoryNames[i], 26)}  ({state})");
            found = true;
        }
        if (!found) Console.WriteLine("Активних видів спорту немає.");
    }

    private static void AddCategory()
    {
        if (!RequireAdmin()) return;
        if (nextCategoryId == int.MaxValue)
        {
            Console.WriteLine("Новий код виду спорту недоступний.");
            return;
        }
        if (categoryCount >= SportCapacity)
        {
            Console.WriteLine("Довідник заповнений.");
            return;
        }
        if (!ReadText("Назва виду спорту: ", out string name)) return;
        // Порівнюємо без урахування регістру, зокрема з вимкненими позиціями.
        for (int i = 0; i < categoryCount; i++)
        {
            if (string.Equals(categoryNames[i], name, StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Такий вид спорту вже є в довіднику.");
                return;
            }
        }
        categoryIds[categoryCount] = nextCategoryId;
        categoryNames[categoryCount] = name;
        categoryActive[categoryCount] = true;
        categoryCount++;
        nextCategoryId++;
        hasUnsavedChanges = true;
        Console.WriteLine($"Додано вид спорту «{name}», код: {nextCategoryId - 1}.");
    }

    private static void DeactivateCategory()
    {
        if (!RequireAdmin()) return;
        if (categoryCount == 0)
        {
            Console.WriteLine("Довідник видів спорту порожній.");
            return;
        }
        ShowCategories(false);
        if (!ReadInt("Код виду спорту для вимкнення: ", 1, int.MaxValue, out int id)) return;
        int index = CategoryIndex(id);
        if (index < 0) { Console.WriteLine("Вид спорту не знайдено."); return; }
        if (!categoryActive[index]) { Console.WriteLine("Цей вид спорту вже вимкнений."); return; }
        // Назва залишається для записів, які вже посилаються на цей код.
        categoryActive[index] = false;
        hasUnsavedChanges = true;
        Console.WriteLine($"Вид спорту «{categoryNames[index]}» вимкнено.");
    }

    private static bool ReadCategory(bool optional, int currentId, out int value)
    {
        value = currentId;
        Console.WriteLine("Оберіть активний вид спорту:");
        ShowCategories(true);
        if (!optional && !HasActiveCategory()) return false;
        while (true)
        {
            if (optional)
                Console.Write($"Код виду спорту [{CategoryName(currentId)}; Enter — залишити]: ");
            else Console.Write("Код виду спорту: ");
            string? input = Console.ReadLine();
            if (input == null) return false;
            input = input.Trim();
            if (optional && input.Length == 0) return true;
            if (int.TryParse(input, out int id))
            {
                int index = CategoryIndex(id);
                if (index >= 0 && categoryActive[index]) { value = id; return true; }
            }
            Console.WriteLine("Помилка: виберіть код наявного активного виду спорту.");
        }
    }

    // Один метод будує обидва режими та не виводить нічого на екран.
    private static int[,] BuildGrid(int[] sportIds, DateTime[] joinedDates, int[] trainings,
        int count, bool sumTrainings)
    {
        int[,] grid = new int[categoryCount, 12];
        for (int k = 0; k < count; k++)
        {
            int row = CategoryIndex(sportIds[k]);
            int col = joinedDates[k].Month - 1;
            if (row >= 0) grid[row, col] += sumTrainings ? trainings[k] : 1;
        }
        return grid;
    }

    private static void ShowCrossTable(int[] sportIds, DateTime[] joinedDates, int[] trainings, int count)
    {
        if (!RequireLogin()) return;
        if (categoryCount == 0)
        {
            Console.WriteLine("Довідник видів спорту порожній: таблицю побудувати неможливо.");
            return;
        }
        if (count == 0)
        {
            Console.WriteLine("Сховище вихованців порожнє: таблицю побудувати неможливо.");
            return;
        }
        Console.WriteLine("1 — Кількість вихованців");
        Console.WriteLine("2 — Сума тренувань на тиждень");
        Console.WriteLine("0 — Повернутися до меню");
        string? choice;
        while (true)
        {
            Console.Write("Ваш вибір: ");
            choice = Console.ReadLine()?.Trim();
            if (choice == null || choice == "0") return;
            if (choice == "1" || choice == "2") break;
            Console.WriteLine("Помилка: виберіть 1, 2 або 0.");
        }
        bool sumTrainings = choice == "2";
        int[,] grid = BuildGrid(sportIds, joinedDates, trainings, count, sumTrainings);
        PrintCrossTable(grid, sumTrainings);
        int unknown = 0;
        for (int i = 0; i < count; i++)
        {
            if (CategoryIndex(sportIds[i]) < 0) unknown++;
        }
        if (unknown > 0)
            Console.WriteLine($"Не враховано записів із невідомим видом спорту: {unknown}.");
    }

    private static void PrintCrossTable(int[,] grid, bool sumTrainings)
    {
        int rows = grid.GetLength(0);
        int cols = grid.GetLength(1);
        const int labelWidth = 26;
        Console.WriteLine(sumTrainings ? "\nСУМА ТРЕНУВАНЬ ЗА ВИДАМИ СПОРТУ ТА МІСЯЦЯМИ ВСТУПУ" :
            "\nКІЛЬКІСТЬ ВИХОВАНЦІВ ЗА ВИДАМИ СПОРТУ ТА МІСЯЦЯМИ ВСТУПУ");
        Console.Write("Вид спорту".PadRight(labelWidth));
        for (int j = 0; j < cols; j++) Console.Write($" {j + 1,5}");
        Console.WriteLine($" {"Разом",6}");
        int[] colTotals = new int[cols];
        int grandTotal = 0;
        for (int i = 0; i < rows; i++)
        {
            // Позначку вимкненої категорії зберігаємо видимою навіть для довгої назви.
            string label = categoryActive[i] ? Fit(categoryNames[i], labelWidth) :
                Fit(categoryNames[i], labelWidth - " (вимк.)".Length) + " (вимк.)";
            Console.Write(label);
            int rowTotal = 0;
            for (int j = 0; j < cols; j++)
            {
                Console.Write($" {grid[i, j],5}");
                rowTotal += grid[i, j];
                colTotals[j] += grid[i, j];
            }
            Console.WriteLine($" {rowTotal,6}");
            grandTotal += rowTotal;
        }
        Console.Write("Разом".PadRight(labelWidth));
        int columnsTotal = 0;
        for (int j = 0; j < cols; j++)
        {
            Console.Write($" {colTotals[j],5}");
            columnsTotal += colTotals[j];
        }
        Console.WriteLine($" {grandTotal,6}");
        Console.WriteLine($"Сума підсумків рядків: {grandTotal}; сума підсумків стовпців: {columnsTotal}.");
        Console.WriteLine(grandTotal == columnsTotal ? "Підсумки збігаються." : "Помилка: підсумки не збігаються.");
    }

    private static void AddAthlete(int[] ids, string[] names, int[] birthYears, int[] sportIds,
        string[] ranks, DateTime[] joinedDates, int[] trainings, ref int count, ref int nextId)
    {
        if (!RequireAdmin()) return;
        if (nextId == int.MaxValue)
        {
            Console.WriteLine("Новий номер вихованця недоступний.");
            return;
        }
        if (count >= Capacity)
        {
            Console.WriteLine("Сховище заповнене: більше записів додати не можна.");
            return;
        }

        if (!HasActiveCategory())
        {
            Console.WriteLine("Немає активних видів спорту. Спочатку додайте вид спорту в довіднику (пункт 11).");
            return;
        }

        Console.WriteLine("\nДОДАВАННЯ ВИХОВАНЦЯ");
        if (!ReadText("Прізвище та ім'я: ", out string name, true) ||
            !ReadInt("Рік народження: ", 1900, DateTime.Today.Year, out int birthYear) ||
            !ReadCategory(false, 0, out int sportId) ||
            !ReadText("Спортивний розряд: ", out string rank) ||
            !ReadDate("Дата вступу (дд.мм.рррр): ", birthYear, out DateTime joinedDate) ||
            !ReadInt("Кількість тренувань на тиждень (0–28): ", 0, 28, out int trainingCount))
        {
            Console.WriteLine("Введення перервано; запис не додано.");
            return;
        }

        StoreAthlete(ids, names, birthYears, sportIds, ranks, joinedDates, trainings,
            ref count, ref nextId, name, birthYear, sportId, rank, joinedDate, trainingCount);
        Console.WriteLine($"Додано вихованця №{ids[count - 1]}.");
    }

    private static void StoreAthlete(int[] ids, string[] names, int[] birthYears, int[] sportIds,
        string[] ranks, DateTime[] joinedDates, int[] trainings, ref int count, ref int nextId,
        string name, int birthYear, int sportId, string rank, DateTime joinedDate, int trainingCount)
    {
        if (!RequireAdmin()) return;
        // Однаковий індекс у всіх масивах відповідає одному вихованцю.
        ids[count] = nextId;
        names[count] = name;
        birthYears[count] = birthYear;
        sportIds[count] = sportId;
        ranks[count] = rank;
        joinedDates[count] = joinedDate;
        trainings[count] = trainingCount;
        count++;
        nextId++;
        hasUnsavedChanges = true;
    }

    private static void AddExamples(int[] ids, string[] names, int[] birthYears, int[] sportIds,
        string[] ranks, DateTime[] joinedDates, int[] trainings, ref int count, ref int nextId)
    {
        if (!RequireAdmin()) return;
        const int exampleCount = 6;
        if (nextId > int.MaxValue - exampleCount)
        {
            Console.WriteLine("Недостатньо вільних номерів для шести записів.");
            return;
        }
        if (Capacity - count < exampleCount)
        {
            Console.WriteLine("Для шести готових записів недостатньо місця у сховищі.");
            return;
        }

        string[] exampleNames = { "Іван Петренко", "Марія Коваль", "Олег Мельник", "Анна Бойко", "Андрій Шевченко", "Софія Ткач" };
        int[] ages = { 9, 11, 13, 16, 19, 23 };
        int[] activeSports = new int[categoryCount];
        int activeCount = 0;
        for (int i = 0; i < categoryCount; i++)
        {
            if (categoryActive[i]) activeSports[activeCount++] = categoryIds[i];
        }
        if (activeCount == 0)
        {
            Console.WriteLine("Немає активних видів спорту. Спочатку додайте вид спорту в довіднику (пункт 11).");
            return;
        }
        string[] exampleRanks = { "початковий", "III юнацький", "II юнацький", "I юнацький", "III дорослий", "II дорослий" };
        int[] exampleTrainings = { 2, 3, 3, 4, 4, 5 };
        int year = DateTime.Today.Year;
        for (int i = 0; i < exampleCount; i++)
        {
            StoreAthlete(ids, names, birthYears, sportIds, ranks, joinedDates, trainings,
                ref count, ref nextId, exampleNames[i], year - ages[i], activeSports[i % activeCount],
                exampleRanks[i], DateTime.Today.AddYears(-2), exampleTrainings[i]);
        }
        Console.WriteLine("Додано 6 готових записів.");
    }

    private static void ShowAthletes(int[] ids, string[] names, int[] birthYears, int[] sportIds,
        string[] ranks, DateTime[] joinedDates, int[] trainings, int count)
    {
        if (!RequireLogin()) return;
        if (count == 0)
        {
            Console.WriteLine("Записів поки немає.");
            return;
        }

        PrintAthleteHeader();
        for (int i = 0; i < count; i++)
        {
            PrintAthleteRow(ids[i], names[i], birthYears[i], CategoryName(sportIds[i]),
                ranks[i], joinedDates[i], trainings[i]);
        }
        Console.WriteLine($"Записів: {count}.");
        Console.WriteLine("Розподіл за віковими групами (приблизний вік: поточний рік мінус рік народження):");
        Console.WriteLine($"До 12 років: {CountAgeGroup(birthYears, count, DateTime.Today.Year, 0, 11)}");
        Console.WriteLine($"12–17 років: {CountAgeGroup(birthYears, count, DateTime.Today.Year, 12, 17)}");
        Console.WriteLine($"18 років і старші: {CountAgeGroup(birthYears, count, DateTime.Today.Year, 18, int.MaxValue)}");
    }

    // Повертає індекс запису або -1, якщо номера немає.
    private static int FindIndexById(int[] ids, int count, int id)
    {
        for (int i = 0; i < count; i++)
        {
            if (ids[i] == id) return i;
        }
        return -1;
    }

    // Фіксовані ширини не дозволяють довгим значенням розсувати стовпці.
    private static void PrintAthleteHeader()
    {
        Console.WriteLine($"\n{"№",4}  {Fit("Прізвище та ім'я", 26)}  {"Рік",5}  {Fit("Вид спорту", 24)}  {Fit("Розряд", 20)}  {"Вступ",10}  {"Трен./тиж.",10}");
    }

    private static void PrintAthleteRow(int id, string name, int year, string sport,
        string rank, DateTime joined, int trainings)
    {
        Console.WriteLine($"{id,4}  {Fit(name, 26)}  {year,5}  {Fit(sport, 24)}  {Fit(rank, 20)}  {joined:dd.MM.yyyy}  {trainings,10}");
    }

    private static void SearchAthletes(int[] ids, string[] names, int[] birthYears, int[] sportIds,
        string[] ranks, DateTime[] joinedDates, int[] trainings, int count)
    {
        if (!RequireLogin()) return;
        if (count == 0)
        {
            Console.WriteLine("Сховище порожнє: шукати нічого.");
            return;
        }

        Console.WriteLine("1 — Пошук за текстовими полями");
        Console.WriteLine("2 — Пошук за діапазоном років народження");
        Console.WriteLine("0 — Повернутися до меню");
        Console.Write("Ваш вибір: ");
        string? choice = Console.ReadLine()?.Trim();
        if (choice == null || choice == "0") return;

        if (choice == "1")
        {
            Console.WriteLine("1 — Збіг будь-де у полі");
            Console.WriteLine("2 — Збіг тільки з початку поля");
            Console.WriteLine("0 — Повернутися до меню");
            string? mode;
            while (true)
            {
                Console.Write("Режим пошуку: ");
                mode = Console.ReadLine()?.Trim();
                if (mode == null || mode == "0") return;
                if (mode == "1" || mode == "2") break;
                Console.WriteLine("Помилка: виберіть 1, 2 або 0.");
            }
            Console.Write("Пошуковий запит: ");
            string? input = Console.ReadLine();
            if (input == null) return;
            string query = Normalize(input);
            if (query.Length == 0)
            {
                Console.WriteLine("Нічого шукати.");
                return;
            }
            PrintSearchResults(ids, names, birthYears, sportIds, ranks, joinedDates, trainings,
                count, query, 0, 0, true, mode == "2");
        }
        else if (choice == "2")
        {
            if (!ReadInt("Рік народження від: ", 1900, DateTime.Today.Year, out int from) ||
                !ReadInt("Рік народження до: ", 1900, DateTime.Today.Year, out int to)) return;
            if (from > to)
            {
                Console.WriteLine("Помилка: нижня межа не може бути більшою за верхню.");
                return;
            }
            PrintSearchResults(ids, names, birthYears, sportIds, ranks, joinedDates, trainings,
                count, string.Empty, from, to, false, false);
        }
        else Console.WriteLine("Помилка: виберіть 1, 2 або 0.");
    }

    private static bool TextMatches(string value, string query, bool fromStart)
    {
        value = Normalize(value);
        return fromStart ? value.StartsWith(query, StringComparison.OrdinalIgnoreCase) :
            value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void PrintSearchResults(int[] ids, string[] names, int[] birthYears, int[] sportIds,
        string[] ranks, DateTime[] joinedDates, int[] trainings, int count,
        string query, int from, int to, bool byText, bool fromStart)
    {
        int found = 0;
        for (int i = 0; i < count; i++)
        {
            string sport = CategoryName(sportIds[i]);
            bool nameMatch = byText && TextMatches(names[i], query, fromStart);
            bool sportMatch = byText && TextMatches(sport, query, fromStart);
            bool rankMatch = byText && TextMatches(ranks[i], query, fromStart);
            bool matches = byText ? nameMatch || sportMatch || rankMatch :
                birthYears[i] >= from && birthYears[i] <= to;
            if (!matches) continue;
            if (found == 0) PrintAthleteHeader();
            PrintAthleteRow(ids[i], names[i], birthYears[i], sport, ranks[i], joinedDates[i], trainings[i]);
            if (byText)
            {
                string fields = "";
                if (nameMatch) fields += "прізвище та ім'я";
                if (sportMatch) fields += (fields.Length > 0 ? ", " : "") + "вид спорту";
                if (rankMatch) fields += (fields.Length > 0 ? ", " : "") + "розряд";
                Console.WriteLine($"     Збіг: {fields}.");
            }
            found++;
        }
        if (found == 0) Console.WriteLine("Записів за цією умовою не знайдено.");
        else Console.WriteLine($"Знайдено записів: {found}.");
    }

    private static void EditAthlete(int[] ids, string[] names, int[] birthYears, int[] sportIds,
        string[] ranks, DateTime[] joinedDates, int[] trainings, int count)
    {
        if (!RequireAdmin()) return;
        if (count == 0)
        {
            Console.WriteLine("Сховище порожнє: змінювати нічого.");
            return;
        }
        if (!ReadInt("Номер вихованця для зміни: ", 1, int.MaxValue, out int id)) return;
        int index = FindIndexById(ids, count, id);
        if (index == -1)
        {
            Console.WriteLine($"Вихованця №{id} не знайдено.");
            return;
        }

        Console.WriteLine("Нові значення (порожній Enter залишає поточне). Номер змінити не можна.");
        // Спочатку перевіряємо всі поля, щоб переривання вводу не змінило запис частково.
        if (!ReadOptionalText("Прізвище та ім'я", names[index], out string name, true) ||
            !ReadOptionalInt("Рік народження", birthYears[index], 1900, DateTime.Today.Year, out int year) ||
            !ReadCategory(true, sportIds[index], out int sportId) ||
            !ReadOptionalText("Спортивний розряд", ranks[index], out string rank) ||
            !ReadOptionalDate(joinedDates[index], year, out DateTime joined) ||
            !ReadOptionalInt("Тренувань на тиждень", trainings[index], 0, 28, out int trainingCount))
        {
            Console.WriteLine("Введення перервано; запис не змінено.");
            return;
        }
        names[index] = name;
        birthYears[index] = year;
        sportIds[index] = sportId;
        ranks[index] = rank;
        joinedDates[index] = joined;
        trainings[index] = trainingCount;
        hasUnsavedChanges = true;
        Console.WriteLine($"Запис №{id} змінено.");
    }

    private static bool ReadOptionalText(string label, string current, out string value, bool isName = false)
    {
        while (true)
        {
            Console.Write($"{label} [{current}]: ");
            string? input = Console.ReadLine();
            if (input == null) { value = current; return false; }
            input = Normalize(input);
            if (input.Length == 0) { value = current; return true; }
            if (input.Length >= 2 && (!isName || LooksLikeName(input)))
            {
                value = input;
                return true;
            }
            Console.WriteLine(isName ?
                "Помилка: введіть щонайменше дві літери; дозволені літери, пробіли, дефіс і апостроф." :
                "Помилка: введіть щонайменше два символи або натисніть Enter.");
        }
    }

    private static bool ReadOptionalInt(string label, int current, int min, int max, out int value)
    {
        while (true)
        {
            Console.Write($"{label} [{current}]: ");
            string? input = Console.ReadLine();
            if (input == null) { value = current; return false; }
            input = input.Trim();
            if (input.Length == 0) { value = current; return true; }
            if (int.TryParse(input, out value) && value >= min && value <= max) return true;
            Console.WriteLine($"Помилка: введіть ціле число від {min} до {max} або натисніть Enter.");
        }
    }

    private static bool ReadOptionalDate(DateTime current, int birthYear, out DateTime value)
    {
        while (true)
        {
            Console.Write($"Дата вступу [{current:dd.MM.yyyy}]: ");
            string? input = Console.ReadLine();
            if (input == null) { value = current; return false; }
            input = input.Trim();
            if (input.Length == 0)
            {
                if (current.Year >= birthYear) { value = current; return true; }
                Console.WriteLine("Поточна дата вступу раніша за новий рік народження; введіть іншу дату.");
                continue;
            }
            if (DateTime.TryParseExact(input, "dd.MM.yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out value) && value.Date <= DateTime.Today && value.Year >= birthYear) return true;
            Console.WriteLine("Помилка: введіть дійсну дату дд.мм.рррр, не пізніше сьогодні і не раніше року народження.");
        }
    }

    private static void DeleteAthlete(int[] ids, string[] names, int[] birthYears, int[] sportIds,
        string[] ranks, DateTime[] joinedDates, int[] trainings, ref int count)
    {
        if (!RequireAdmin()) return;
        if (count == 0)
        {
            Console.WriteLine("Сховище порожнє: видаляти нічого.");
            return;
        }
        if (!ReadInt("Номер вихованця для видалення: ", 1, int.MaxValue, out int id)) return;
        int index = FindIndexById(ids, count, id);
        if (index == -1)
        {
            Console.WriteLine($"Вихованця №{id} не знайдено.");
            return;
        }
        Console.Write($"Видалити вихованця №{id} ({names[index]})? (так/ні): ");
        if (!string.Equals(Console.ReadLine()?.Trim(), "так", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Видалення скасовано.");
            return;
        }
        // Усі поля кожного наступного запису зсуваємо на один спільний індекс вліво.
        for (int i = index; i < count - 1; i++)
        {
            ids[i] = ids[i + 1];
            names[i] = names[i + 1];
            birthYears[i] = birthYears[i + 1];
            sportIds[i] = sportIds[i + 1];
            ranks[i] = ranks[i + 1];
            joinedDates[i] = joinedDates[i + 1];
            trainings[i] = trainings[i + 1];
        }
        count--;
        hasUnsavedChanges = true;
        Console.WriteLine($"Вихованця №{id} видалено. Залишилося записів: {count}.");
    }

    private static void ShowSummary(int[] ids, int[] birthYears, int[] trainings, int count)
    {
        if (!RequireLogin()) return;
        if (!CalculateSummary(ids, birthYears, trainings, count, DateTime.Today.Year,
                out int recordCount, out int under12, out int age12To17, out int age18Plus,
                out int minimum, out int minimumId, out int maximum, out int maximumId, out double average))
        {
            Console.WriteLine("Сховище порожнє: підсумків поки немає.");
            return;
        }
        Console.WriteLine($"Кількість записів: {recordCount}.");
        Console.WriteLine("Розподіл за віковими групами (поточний рік мінус рік народження):");
        Console.WriteLine($"До 12 років: {under12}");
        Console.WriteLine($"12–17 років: {age12To17}");
        Console.WriteLine($"18 років і старші: {age18Plus}");
        Console.WriteLine($"Найменше тренувань на тиждень: {minimum}, номер вихованця: {minimumId}.");
        Console.WriteLine($"Найбільше тренувань на тиждень: {maximum}, номер вихованця: {maximumId}.");
        Console.WriteLine($"Середня кількість тренувань на тиждень: {average:0.##}.");
    }

    // Один прохід: усі результати повертаються через out, метод нічого не виводить.
    private static bool CalculateSummary(int[] ids, int[] birthYears, int[] trainings, int count, int currentYear,
        out int recordCount, out int under12, out int age12To17, out int age18Plus,
        out int minimum, out int minimumId, out int maximum, out int maximumId, out double average)
    {
        recordCount = count;
        under12 = age12To17 = age18Plus = 0;
        minimum = minimumId = maximum = maximumId = 0;
        average = 0;
        if (count == 0) return false;

        minimum = maximum = trainings[0];
        minimumId = maximumId = ids[0];
        long sum = 0;
        for (int i = 0; i < count; i++)
        {
            int age = currentYear - birthYears[i];
            if (age < 12) under12++;
            else if (age < 18) age12To17++;
            else age18Plus++;
            if (trainings[i] < minimum) { minimum = trainings[i]; minimumId = ids[i]; }
            if (trainings[i] > maximum) { maximum = trainings[i]; maximumId = ids[i]; }
            sum += trainings[i];
        }
        average = (double)sum / count;
        return true;
    }

    // Повертає кількість для однієї групи, нічого не виводячи на екран.
    private static int CountAgeGroup(int[] birthYears, int count, int currentYear, int minimumAge, int maximumAge)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
        {
            int age = currentYear - birthYears[i];
            if (age >= minimumAge && age <= maximumAge) total++;
        }
        return total;
    }

    // Прибираємо пробіли по краях і стискаємо повторні всередині.
    private static string Normalize(string? input)
    {
        if (input == null) return "";
        string result = input.Trim();
        while (result.Contains("  "))
        {
            result = result.Replace("  ", " ");
        }
        return result;
    }

    // Довгі значення обрізаємо, короткі доповнюємо до сталої ширини.
    private static string Fit(string value, int width)
    {
        if (value.Length <= width) return value.PadRight(width);
        return value.Substring(0, width - 1) + "…";
    }

    private static bool LooksLikeName(string value)
    {
        int letters = 0;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (char.IsLetter(c)) letters++;
            else if (c != ' ' && c != '-' && c != '\'') return false;
        }
        return letters >= 2;
    }

    private static bool ReadText(string prompt, out string value, bool isName = false)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();
            if (input == null) { value = string.Empty; return false; }
            value = Normalize(input);
            if (value.Length >= 2 && (!isName || LooksLikeName(value))) return true;
            Console.WriteLine(isName ?
                "Помилка: введіть щонайменше дві літери; дозволені літери, пробіли, дефіс і апостроф." :
                "Помилка: введіть щонайменше два символи.");
        }
    }

    private static bool ReadInt(string prompt, int min, int max, out int value)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();
            if (input == null) { value = 0; return false; }
            if (int.TryParse(input.Trim(), out value) && value >= min && value <= max) return true;
            Console.WriteLine($"Помилка: введіть ціле число від {min} до {max}.");
        }
    }

    private static bool ReadDate(string prompt, int birthYear, out DateTime value)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();
            if (input == null) { value = default; return false; }
            if (DateTime.TryParseExact(input.Trim(), "dd.MM.yyyy", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out value) && value.Date <= DateTime.Today && value.Year >= birthYear)
                return true;
            Console.WriteLine("Помилка: введіть дійсну дату дд.мм.рррр, не пізніше сьогодні і не раніше року народження.");
        }
    }

}
