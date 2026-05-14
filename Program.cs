// 1. МОДЕЛИ

using LibrarySystem.Interfaces;
using LibrarySystem.Models;
using System;

namespace LibrarySystem.Models
{
    public class Book 
    {
        //только для чтения
        public string Id { get; } /*идентификатор*/ 
        public string Title { get; } /*название */
        public bool IsAvailable { get; private set; } /*доступность */

        //конструктор
        public Book(string id, string title)
        {
            Id = id;
            Title = title;
            IsAvailable = true;
        }

        //метод для изменения доступности книги
        public void SetAvailable(bool available) => IsAvailable = available;
    }

    public class Reader
    {
        public string Id { get; }
        public string Name { get; }
        public string Type { get; }

        public Reader(string id, string name, string type)
        {
            Id = id;
            Name = name;
            Type = type;
        }
    }

    //Класс записи о выдаче
    public class Loan
    {
        public Book Book { get; } 
        public Reader Reader { get; }
        public DateTime IssueDate { get; } /*дата выдачи*/
        public DateTime DueDate { get; } /*дата возврата*/
        public bool IsReturned { get; private set; } /*возвращена ли*/

        //конструктор
        public Loan(Book book, Reader reader, DateTime issueDate, DateTime dueDate)
        {
            Book = book;
            Reader = reader;
            IssueDate = issueDate;
            DueDate = dueDate;
            IsReturned = false;
        }

        //Метод для проверки просроченной книги
        public bool IsOverdue(DateTime currentDate) => !IsReturned && currentDate > DueDate;
        public void MarkReturned() => IsReturned = true; /*Метод для отметки книги как возвращенную*/
    }
}

// 2. ИНТЕРФЕЙСЫ

namespace LibrarySystem.Interfaces
{
    // Интерфейс правил выдачи
    public interface ILoanPolicy
    {
        int GetMaxBooks(Reader reader); /*сколько максимум можно выдать книг*/
        int GetLoanDays(Reader reader); /*на сколько дней выдается книга*/
        bool CanLoan(Reader reader, int currentLoans); /*можно ли выдать книгу учитывая уже взятые книги*/
    }

    // Интерфейс сервиса уведомлений о просрочке
    public interface IOverdueNotifier
    {
        //метод принимает читателя и список просроченных книг
        void NotifyOverdue(Reader reader, System.Collections.Generic.List<Loan> overdueLoans);
    }


    //Интерфейсы репозиториев  
    public interface IBookRepository
    {
        Book GetById(string id); /*найти книгу по id*/
        void Update(Book book); /*обновить хранилище*/
    }

    public interface IReaderRepository
    {
        Reader GetById(string id); /*найти читателя по id*/
    }

    public interface ILoanRepository /*хранение записей о выдаче*/
    {
        void Add(Loan loan); /*добавляем запись о выдаче*/

        //получить все невозвращённые выдачи конкретного читателя
        System.Collections.Generic.List<Loan> GetActiveByReader(string readerId);
        System.Collections.Generic.List<Loan> GetAllActive(); /*всех читателей*/
        void Update(Loan loan);

    }


    // 3. ПРАВИЛА ВЫДАЧИ

    namespace LibrarySystem.Policies
    {
        // обычный читатель 
        public class RegularPolicy : ILoanPolicy
        {
            public int GetMaxBooks(Reader reader) => 3;
            public int GetLoanDays(Reader reader) => 14;
            public bool CanLoan(Reader reader, int currentLoans) => currentLoans < 3; /*Можно выдать если текущ кол во взятых книг < 3*/
        }

        // преподаватель/сотрудник
        public class TeacherPolicy : ILoanPolicy
        {
            public int GetMaxBooks(Reader reader) => 10;
            public int GetLoanDays(Reader reader) => 45;
            public bool CanLoan(Reader reader, int currentLoans) => currentLoans < 10;
        }
    }


    // 4. СЕРВИС УВЕДОМЛЕНИЙ О ПРОСРОЧКЕ

    namespace LibrarySystem.Notifiers
    {
        public class ConsoleOverdueNotifier : IOverdueNotifier 
        {
            //функция вывода инфы о просрочках
            public void NotifyOverdue(Reader reader, System.Collections.Generic.List<Loan> overdueLoans)
            {
                Console.WriteLine($"\nПросрочка у {reader.Name} ({reader.Type}) ");
                foreach (var loan in overdueLoans)
                {
                    Console.WriteLine($"Просрочена книга: {loan.Book.Title}, должна быть возвращена до {loan.DueDate:yyyy-MM-dd}");
                }
            }
        }
    }

    // 5. СЕРВИС БИБЛИОТЕКИ

    namespace LibrarySystem.Services
    {
        public class LibraryService
        {
            //поля классов, хранят ссылки на объекты репозиториев, уведомителя и правила выдачи
            private readonly IBookRepository _books;
            private readonly IReaderRepository _readers;
            private readonly ILoanRepository _loans;
            private readonly IOverdueNotifier _notifier;
            private ILoanPolicy _policy;

            public LibraryService(
                IBookRepository books,
                IReaderRepository readers,
                ILoanRepository loans,
                IOverdueNotifier notifier,
                ILoanPolicy initialPolicy)
            {
                _books = books;
                _readers = readers;
                _loans = loans;
                _notifier = notifier;
                _policy = initialPolicy;
            }

            // Замена правила выдачи без изменения сервиса
            public void SetPolicy(ILoanPolicy newPolicy) 
            {
                _policy = newPolicy; /*заменяем старое правило новым*/
                Console.WriteLine($"\n[Правило выдачи изменено на: {newPolicy.GetType().Name}]"); /*возвращаем имя класса*/
            }

            //Метод выдачи книги
            public bool LoanBook(string bookId, string readerId) 
            {
                //Получаем книгу и читателя из репозиториев
                var book = _books.GetById(bookId);
                var reader = _readers.GetById(readerId);

                //проверка что книга, читатель сущ и книга доступна
                if (book == null || reader == null || !book.IsAvailable)
                {
                    string bookTitle = book == null ? bookId : book.Title;
                    Console.WriteLine($"Отказ: книга {bookTitle} недоступна");
                    return false;
                }

                var activeLoans = _loans.GetActiveByReader(readerId); /*получаем список всех невозвращенных книг*/
                if (!_policy.CanLoan(reader, activeLoans.Count)) /*может ли читатель взять еще 1 книгу*/
                {
                    Console.WriteLine($"Отказ: {reader.Name} достиг лимита ({_policy.GetMaxBooks(reader)} книг)");
                    return false;
                }

                var issueDate = DateTime.Now; /*Получаем текущую дату и время*/
                var dueDate = issueDate.AddDays(_policy.GetLoanDays(reader)); /*Вычисляем дату возврата*/
                var loan = new Loan(book, reader, issueDate, dueDate); /*создаем запись о выдаче*/
                book.SetAvailable(false); 

                _books.Update(book); 
                _loans.Add(loan);

                Console.WriteLine($"{reader.Name} ({reader.Type}) взял {book.Title}. Срок до {dueDate:yyyy-MM-dd} ({_policy.GetLoanDays(reader)} дней)");
                return true;
            }

            //метод проверки просрочек
            public void CheckOverdue()
            {
                var allLoans = _loans.GetAllActive(); /*получаем все активные выдачи */
                var overdueByReader = new System.Collections.Generic.Dictionary<Reader, System.Collections.Generic.List<Loan>>();

                foreach (var loan in allLoans)
                {
                    if (loan.IsOverdue(DateTime.Now)) /*проверяем просрочена ли книга*/
                    {
                        if (!overdueByReader.ContainsKey(loan.Reader)) /*Если читателя ещё нет в словаре*/
                        {
                            overdueByReader[loan.Reader] = new System.Collections.Generic.List<Loan>();
                        }
                        overdueByReader[loan.Reader].Add(loan); /*Добавляем просроченную выдачу в список читателя*/
                    }
                }

                if (overdueByReader.Count == 0)
                {
                    Console.WriteLine("Просрочек нет");
                }
                else
                {
                    foreach (var kvp in overdueByReader) /*перебираем каждого читателя и его список просрочек*/
                    {
                        _notifier.NotifyOverdue(kvp.Key, kvp.Value);/* метод сообщения с читателем и списком просрочек*/
                    }
                }
            }

            //возврат
            public void ReturnBook(string bookId, string readerId)
            {
                var loans = _loans.GetActiveByReader(readerId);
                Loan foundLoan = null; /*для сохранения найденной выдачи*/
                foreach (var loan in loans)
                {
                    if (loan.Book.Id == bookId)
                    {
                        foundLoan = loan; /*сохраняем выдачу*/
                        break;
                    }
                }
                if (foundLoan != null)
                {
                    foundLoan.MarkReturned(); /*помечаем книгу как возвращенную*/
                    foundLoan.Book.SetAvailable(true); /*делаем книгу доступной*/
                    _loans.Update(foundLoan);
                    _books.Update(foundLoan.Book);
                    Console.WriteLine($"{foundLoan.Reader.Name} вернул {foundLoan.Book.Title}");
                }
            }
        }
    }

    // 6. РЕПОЗИТОРИИ

    namespace LibrarySystem.Repositories
    {
        //репозиторий книг
        public class MemoryBookRepository : IBookRepository
        {
            //словарь где string — ключ (ID книги), Book — значение 
            private readonly System.Collections.Generic.Dictionary<string, Book> _books = new System.Collections.Generic.Dictionary<string, Book>();

            public MemoryBookRepository()
            {
                //книга с ключом и названием
                _books["B1"] = new Book("B1", "Война и мир");
                _books["B2"] = new Book("B2", "Преступление и наказание");
                _books["B3"] = new Book("B3", "Мастер и Маргарита");
                _books["B4"] = new Book("B4", "Мертвые души");
            }

            //поиск книги по ID
            public Book GetById(string id)
            {
                _books.TryGetValue(id, out Book book); /*если ключ найден, в переменную book записывается найденное значение*/
                return book;
            }

            public void Update(Book book) { }
        }

        //репозиторий читателей 
        public class MemoryReaderRepository : IReaderRepository
        {
            //string - ключ (ID), Reader - значение
            private readonly System.Collections.Generic.Dictionary<string, Reader> _readers = new System.Collections.Generic.Dictionary<string, Reader>();

            public MemoryReaderRepository()
            {
                _readers["R1"] = new Reader("R1", "Иван Петров", "regular");
                _readers["R2"] = new Reader("R2", "Анна Иванова", "teacher");
            }

            public Reader GetById(string id)
            {
                _readers.TryGetValue(id, out Reader reader);
                return reader;
            }
        }

        //репозиторий записей о выдаче
        public class MemoryLoanRepository : ILoanRepository
        {
            //Список для хранения всех записей о выдаче
            private readonly System.Collections.Generic.List<Loan> _loans = new System.Collections.Generic.List<Loan>();

            public void Add(Loan loan) => _loans.Add(loan); /*Метод добавления новой записи о выдаче*/

            public System.Collections.Generic.List<Loan> GetActiveByReader(string readerId) /*Все невозвращенные выдачи читателя*/
            {
                var result = new System.Collections.Generic.List<Loan>();
                foreach (var loan in _loans)
                {
                    if (loan.Reader.Id == readerId && !loan.IsReturned)
                    {
                        result.Add(loan);
                    }
                }
                return result;
            }

            public System.Collections.Generic.List<Loan> GetAllActive() /*Все активные выдачи всех читателей.*/
            {
                var result = new System.Collections.Generic.List<Loan>();
                foreach (var loan in _loans)
                {
                    if (!loan.IsReturned)
                    {
                        result.Add(loan);
                    }
                }
                return result;
            }

            public void Update(Loan loan) { }/* обновляем записи*/
        }
    }

    namespace LibrarySystem
    {
        class Program
        {
            static void Main()
            {
                //создаем все репозитории
                var books = new Repositories.MemoryBookRepository();
                var readers = new Repositories.MemoryReaderRepository();
                var loans = new Repositories.MemoryLoanRepository();
                var notifier = new Notifiers.ConsoleOverdueNotifier();

                //создаем сервис библиотеки и передаем все репозитории
                var service = new Services.LibraryService(books, readers, loans, notifier, new Policies.RegularPolicy());

                // Выдача книги разным категориям читателей
                Console.WriteLine("1. ВЫДАЧА КНИГ РАЗНЫМ КАТЕГОРИЯМ \n");

                Console.WriteLine(" Обычный читатель ");
                service.LoanBook("B1", "R1"); 
                service.LoanBook("B2", "R1");
                service.LoanBook("B3", "R1");
                service.LoanBook("B1", "R1");  // 4-я книга - отказ
                service.LoanBook("B4", "R1");  // 5-я книга - отказ

                service.ReturnBook("B1", "R1");
                service.ReturnBook("B2", "R1");
                service.ReturnBook("B3", "R1");

                Console.WriteLine("\n Преподаватель ");
                service.SetPolicy(new Policies.TeacherPolicy());
                service.LoanBook("B1", "R2");
                service.LoanBook("B2", "R2");
                service.LoanBook("B3", "R2");
                service.LoanBook("B4", "R2");

                // 2. Замена правила выдачи без изменения сервиса
                Console.WriteLine("\n\n 2. ЗАМЕНА ПРАВИЛА ВЫДАЧИ БЕЗ ИЗМЕНЕНИЯ СЕРВИСА \n");

                var sameService = new Services.LibraryService(books, readers, loans, notifier, new Policies.RegularPolicy());
                sameService.LoanBook("B1", "R1");
                sameService.SetPolicy(new Policies.TeacherPolicy());
                sameService.LoanBook("B2", "R1");

                // 3. Подстановка реализаций через общий интерфейс
                Console.WriteLine("\n\n3. ПОДСТАНОВКА РЕАЛИЗАЦИЙ ЧЕРЕЗ ОБЩИЙ ИНТЕРФЕЙС\n");

                // RegularPolicy
                var testService1 = new Services.LibraryService(books, readers, loans, notifier, new Policies.RegularPolicy());
                Console.Write("RegularPolicy: ");
                testService1.LoanBook("B3", "R1");

                // TeacherPolicy
                var testService2 = new Services.LibraryService(books, readers, loans, notifier, new Policies.TeacherPolicy());
                Console.Write("TeacherPolicy: ");
                testService2.LoanBook("B3", "R1");

                // Дополнительно: демонстрация уведомлений о просрочке
                Console.WriteLine("\n\n ДОПОЛНИТЕЛЬНО: УВЕДОМЛЕНИЯ О ПРОСРОЧКЕ \n");

                var notifierOnly = new Notifiers.ConsoleOverdueNotifier();
                var reader = new Reader("R999", "Тестовый читатель", "regular");
                var book = new Book("B999", "Старая книга");
                var testLoan = new Loan(book, reader, DateTime.Now.AddDays(-30), DateTime.Now.AddDays(-16));
                var overdueLoans = new System.Collections.Generic.List<Loan>();
                overdueLoans.Add(testLoan);
                notifierOnly.NotifyOverdue(reader, overdueLoans);
            }
        }
    }
}