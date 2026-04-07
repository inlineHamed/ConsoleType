using System.Diagnostics;
using System.Text.RegularExpressions;

// TODO:
//  sleep time detector
//  generalize method
//  better table render



const string sourceFilePath = "source.txt";
const string hardWordsPath = "hard.txt";
const string charModeSource = "12347890";//"abcdefghijklmnopqrstuvwxyz12347890.:;\"'";
List<string>? source = null;
var random = new Random();
const int wpmThershold = 60;
const float accuracyThershold = 0.8f;
const int minimumTextTokenSize = 5;
const int maximumTextTokenSize = 10;
const int progressGoal = 5;
const int penaltyThreshold = 30;
const int timeAlarmPeriodInMinutes = 5;

RegisterExceptionHandler();

Console.BackgroundColor = ConsoleColor.Black;
Console.ForegroundColor = ConsoleColor.White;

float bestWpm = 0;

var timeAlarmStart = Stopwatch.GetTimestamp();
var numberOfTimeAlarmShowed = 0;

while (true)
{
    try
    {
        var mode = GetMode();
        switch (mode)
        {
            case Mode.Text: RunTextMode(); break;
            case Mode.Char: RunCharMode(); break;
            case Mode.Hard: RunHardMode(); break;
        }
    }
    catch (ExitException)
    {
        Console.WriteLine();
    }
}

void ShowTimeAlarm()
{
    if (Stopwatch.GetElapsedTime(timeAlarmStart).TotalMinutes / timeAlarmPeriodInMinutes > (numberOfTimeAlarmShowed + 1))
    {
        numberOfTimeAlarmShowed++;

        var savedForegroundColor = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.WriteLine($"{(int)Stopwatch.GetElapsedTime(timeAlarmStart).TotalMinutes} minutes of excercising!");
        Console.ForegroundColor = savedForegroundColor;
    }
}

string GetOriginalText()
{
    if (source is null)
    {
        if (!File.Exists(sourceFilePath))
        {
            throw new ErrorMessage($"no file in {sourceFilePath}");
        }

        var sourceContent = File.ReadAllText(sourceFilePath);
        if (sourceContent is null)
        {
            throw new ErrorMessage($"no content in {sourceFilePath}");
        }

        var rawSource = sourceContent
            .Replace("\n", "")
            .Replace("\r", "")
            .Replace("—", "-")
            .Replace("\"", "")
            .Split('.');

        source = [];
        for (var i = 0; i < rawSource.Length; i++)
        {
            var sentence = rawSource[i];

            sentence = Regex.Replace(sentence, @"\s+", " ").Trim();

            var tokens = sentence.Split(' ');
            if (tokens.Length is > minimumTextTokenSize and < maximumTextTokenSize)
            {
                source.Add(sentence);
            }
        }
    }

    var index = random.Next(source.Count);
    return source[index];
}

void RunTextMode()
{
    var wpm = 0f;
    var accuracy = 0f;
    var tryCount = 0;

    while (true) // over texts
    {
        var originalText = GetOriginalText();
        tryCount = 0;
        bestWpm = 0;

        Console.WriteLine(originalText);

        var words = originalText.Split(' ').ToArray();
        var wordIndex = 0;

        while (true) // over words
        {
            var currentText = string.Join(' ', words[..(wordIndex + 1)]);
            (wpm, accuracy) = RunSession(currentText);
            tryCount++;

            if (wpm > wpmThershold && accuracy > accuracyThershold)
            {
                ShowTimeAlarm();

                if (wordIndex == words.Length - 1)
                {
                    Console.WriteLine($"Done after {tryCount} try!");
                    break;
                }

                wordIndex++;

                if (wordIndex is 0 || words[wordIndex].Length <= 2)
                {
                    // No singleMode for next word
                }
                else
                {
                    SingleWord(words[wordIndex]);

                    if (wordIndex > 1)
                    {
                        DoubleWords(string.Join(' ', words[(wordIndex - 1)..(wordIndex + 1)]));
                    }

                    bestWpm = 0;
                }
            }

            ShowTimeAlarm();
        }
    }

    void SingleWord(string word)
    {
        bestWpm = 0;
        var failedTried = 0;

        var passed = false;
        var isFail = false;

        while (!passed)
        {
            (wpm, accuracy) = RunSession(word);
            tryCount++;

            if (wpm >= wpmThershold * 1.2 && accuracy is 1)
            {
                passed = true;
            }
            else if (bestWpm > wpmThershold * 0.7)
            {
                failedTried = 0;
                isFail = false;
            }
            else
            {
                failedTried++;
                isFail = true;
            }

            PrintProgress(0, 1, wpmThershold * 1.2f, failedTried, passed, isFail);
            ShowTimeAlarm();

            if (failedTried >= 20)
            {
                PracticeWord(word, wpmThershold);
                passed = true;
            }
        }
    }

    void DoubleWords(string words)
    {
        var accurateCount = 0;
        bestWpm = 0;

        do
        {
            (wpm, accuracy) = RunSession(words);
            ShowTimeAlarm();

            tryCount++;
            if (accuracy is 1)
            {
                accurateCount++;
            }
            else
            {
                accurateCount = 0;
            }
            if (accurateCount > 6)
            {
                break;
            }
        } while (wpm < wpmThershold * 1.1 || accuracy is not 1);
    }
}

(float wpm, float accuracy) RunSession(string originalText, bool skipEnter = true)
{
    Console.WriteLine("==============");

    Console.ForegroundColor = ConsoleColor.DarkGray;
    Console.WriteLine(originalText);
    Console.CursorTop--;
    Console.CursorLeft = 0;

    Console.ForegroundColor = ConsoleColor.White;
    var (typedText, startTime) = GetInputAndShowLiveWpm(originalText, showLiveWpm: false, skipEnter);
    var duration = Stopwatch.GetElapsedTime(startTime);

    var originalWords = originalText.Split(' ');
    var typedWords = typedText.Split(' ');

    var correctWords = ShowFeedback(originalWords, typedWords);

    var (wpm, accuracy) = ShowReport(duration, originalWords, typedWords, correctWords);

    return (wpm, accuracy);
}

(string typedText, long startTime) GetInputAndShowLiveWpm(string originalText, bool showLiveWpm, bool skipEnter)
{
    var typedText = string.Empty;
    Console.WriteLine();
    var top = Console.CursorTop - 1;
    Console.CursorTop = top;
    var counter = 0;
    long? startTime = null;

    while (true)
    {
        var key = Console.ReadKey(intercept: false);
        startTime ??= Stopwatch.GetTimestamp();

        if (key.Key is ConsoleKey.Enter)
        {
            return (typedText, startTime.Value);
        }

        if (key.Key is ConsoleKey.Backspace)
        {
            if (typedText == string.Empty)
            {
                counter = 0;
            }
            else if (key.Modifiers is ConsoleModifiers.Control)
            {
                var end = counter;
                var lastStart = originalText.LastIndexOf(' ', Math.Min(counter, originalText.Length - 1)) + 1;
                counter = lastStart;
                typedText = typedText[..lastStart];

                Console.CursorLeft = counter;
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write(originalText[lastStart..end]);
                Console.ForegroundColor = ConsoleColor.White;
            }
            else
            {
                counter--;
                typedText = typedText[..^1];

                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write(Console.CursorLeft < originalText.Length ? originalText[Console.CursorLeft] : ' ');
                Console.ForegroundColor = ConsoleColor.White;
            }

            Console.CursorLeft = counter;
        }
        else if (key.Modifiers is ConsoleModifiers.Alt && key.KeyChar is 'x' or 'X')
        {
            throw new ExitException();
        }
        else
        {
            counter++;
            typedText += key.KeyChar;

            if (skipEnter && typedText == originalText)
            {
                return (typedText, startTime.Value);
            }
        }

        if (showLiveWpm && counter % 4 is 0)
        {
            var wordCount = typedText.Count(' ') + 1;
            var time = Stopwatch.GetElapsedTime(startTime.Value);
            var wpm = wordCount / time.TotalMinutes;

            if (wpm < 1000)
            {
                Console.CursorVisible = false;
                Console.CursorTop = top + 1;
                Console.CursorLeft = 0;
                Console.Write(wpm.ToString("0") + "  ");
                Console.CursorTop = top;
                Console.CursorLeft = typedText.Length;
                Console.CursorVisible = true;
            }
        }
    }
}

static List<string> ShowFeedback(string[] originalWords, string[] typedWords)
{
    Console.CursorLeft = 0;

    var savedForegroundColor = Console.ForegroundColor;
    List<string> correctWords = [];
    var correctText = string.Empty;
    foreach (var (typedWord, index) in typedWords.Select((x, i) => (x, i)))
    {
        if (index >= originalWords.Length)
        {
            Console.ForegroundColor = ConsoleColor.Red;
        }
        else if (typedWord == originalWords[index])
        {
            Console.ForegroundColor = ConsoleColor.Green;
            correctWords.Add(typedWord);
            correctText += string.Join("", Enumerable.Repeat(' ', typedWord.Length + 1));
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            correctText += originalWords[index] + ' ';
        }

        Console.Write(typedWord + ' ');
    }

    if (correctText.Trim() != string.Empty)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine(Environment.NewLine + correctText);
    }
    else
    {
        Console.WriteLine();
    }

    Console.ForegroundColor = savedForegroundColor;
    return correctWords;
}

(float wpm, float accuracy) ShowReport(TimeSpan duration, string[] originalWords, string[] typedWords, List<string> correctWords)
{
    var accuracy = (float)correctWords.Count / originalWords.Length;

    var rawWpm = Math.Max(0, (float)(((float)typedWords.Sum(w => w.Length + 1) - 1) / 6 / duration.TotalMinutes));
    var wpm = Math.Max(0, (float)(((float)correctWords.Sum(w => w.Length + 1) - 1) / 6 / duration.TotalMinutes));

    var showInSingleColor = true;

    if (accuracy > accuracyThershold && wpm > bestWpm)
    {
        if (bestWpm is not 0)
        {
            Console.Write($"WPM: ");
            var savedForegroundColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write($"{wpm:0} ");
            Console.ForegroundColor = savedForegroundColor;
            Console.Write($"{new string(' ', 9 - Console.CursorLeft)}| Raw: {rawWpm:0} ");
            Console.Write($"{new string(' ', 22 - Console.CursorLeft)}| ACC: {accuracy * 100:0}% ");
            Console.WriteLine($"{new string(' ', 34 - Console.CursorLeft)}| DUR: {duration.TotalSeconds:0}s");

            showInSingleColor = false;
        }

        bestWpm = wpm;
    }

    if (showInSingleColor)
    {
        Console.Write($"WPM: {wpm:0} ");
        Console.Write($"{new string(' ', 9 - Console.CursorLeft)}| Raw: {rawWpm:0} ");
        Console.Write($"{new string(' ', 22 - Console.CursorLeft)}| ACC: {accuracy * 100:0}% ");
        Console.WriteLine($"{new string(' ', 34 - Console.CursorLeft)}| DUR: {duration.TotalSeconds:0}s");
    }

    return (wpm, accuracy);
}

static void PrintProgress(int progress, int goal, float wpmGoal, int failedTried, bool isPass, bool isFail)
{
    ConsoleColor? savedForegroundColor = null;
    if (isPass || isFail)
    {
        savedForegroundColor = Console.ForegroundColor;
        Console.ForegroundColor = isPass ? ConsoleColor.Green : ConsoleColor.Red;
    }
    Console.Write(progress);
    if (savedForegroundColor is not null)
    {
        Console.ForegroundColor = savedForegroundColor.Value;
    }

    Console.Write($" / {goal} ");
    Console.Write($"{new string(' ', 9 - Console.CursorLeft)}| Goal: {wpmGoal:0} ");
    Console.WriteLine($"{new string(' ', 22 - Console.CursorLeft)}| Failed: {failedTried}");
}

void PracticeWord(string word, float wpmGoal)
{
    AddHardWord(word, doneWpm: null);

    var currentIndex = word.Length <= 4 ? word.Length : 3;
    var penalty = 0;

    do
    {
        var currentPart = word[..currentIndex];
        var currentWpmGoal = wpmGoal * word.Length / currentIndex * (100 + (penalty * 10)) / 100;

        bestWpm = 0;
        var progress = 0;
        var failedTried = 0;

        while (true)
        {
            var (wpm, accuracy) = RunSession(currentPart, skipEnter: true);

            var isPass = accuracy is 1 && wpm >= currentWpmGoal;
            var isFail = false;

            if (isPass)
            {
                progress++;

                if (progress > progressGoal * 0.3)
                {
                    failedTried = 0;
                }
            }
            else
            {
                if (accuracy is not 1 || wpm < currentWpmGoal * 0.4)
                {
                    progress = progress is 0 ? 0 : progress - 1;
                    failedTried++;
                    isFail = true;
                }
            }

            PrintProgress(progress, progressGoal, currentWpmGoal, failedTried, isPass, isFail);
            ShowTimeAlarm();

            if (progress is progressGoal)
            {
                currentIndex++;
                penalty = 0;
                break;
            }
            if (failedTried >= penaltyThreshold && currentIndex > 1)
            {
                currentIndex--;
                penalty++;
                break;
            }
        }
    }
    while (currentIndex < word.Length + 1);

    AddHardWord(word, doneWpm: (uint)bestWpm);
}

void RunCharMode()
{
    while (true)
    {
        var length = random.Next(15, 25);
        var originalText = string.Join(" ", Enumerable.Range(0, length).Select(_ => charModeSource[random.Next(charModeSource.Length)]));

        _ = RunSession(originalText);
        ShowTimeAlarm();
    }
}

static Mode GetMode()
{
    while (true)
    {
        Console.Write("Select mode: [T]ext, [C]har, [H]ard? ");
        var key = Console.ReadKey(intercept: false).KeyChar;
        Console.WriteLine();
        if (key is 't' or 'T')
        {
            return Mode.Text;
        }
        else if (key is 'c' or 'C')
        {
            return Mode.Char;
        }
        else if (key is 'h' or 'H')
        {
            return Mode.Hard;
        }
    }
}

static void RegisterExceptionHandler()
{
    AppDomain.CurrentDomain.UnhandledException += static (object sender, UnhandledExceptionEventArgs e) =>
    {
        var exception = (Exception)e.ExceptionObject;

        var savedBackgroundColor = Console.BackgroundColor;
        Console.BackgroundColor = ConsoleColor.Red;
        Console.WriteLine(exception.Message);
        Console.ForegroundColor = savedBackgroundColor;
    };
}

static void AddHardWord(string word, uint? doneWpm)
{
    var words = LoadHardWords();

    var notExists = true;
    for (var i = 0; i < words.Count; i++)
    {
        if (words[i].word == word)
        {
            if (doneWpm is not null)
            {
                words[i] = (word, words[i].passCount + 1, Math.Max(words[i].bestWpm, doneWpm.Value));
            }

            notExists = false;
            break;
        }
    }

    if (notExists)
    {
        words.Add((word, doneWpm is null ? 0u : 1, doneWpm ?? 0));
    }

    File.WriteAllLines(hardWordsPath, words.Select(w => $"{w.word}:{w.passCount}:{w.bestWpm}"));
}

static List<(string word, uint passCount, uint bestWpm)> LoadHardWords()
{
    var fileLines = File.Exists(hardWordsPath)
            ? File.ReadAllLines(hardWordsPath)
            : [];

    var words = fileLines
        .Select((w, l) => (w.Split(':', count: 3), l: l + 1))
        .Select(x => x.Item1.Length is 3 ? (word: x.Item1[0], passCount: x.Item1[1], bestWpm: x.Item1[2], x.l) : throw new ErrorMessage($"invalid syntax on line {x.l} file {hardWordsPath}"))
        .Select(x => (
            x.word,
            passCount: uint.TryParse(x.passCount, out var passCount) ? passCount : throw new ErrorMessage($"invalid passCount on line {x.l} file {hardWordsPath}"),
            bestWpm: uint.TryParse(x.bestWpm, out var bestWpm) ? bestWpm : throw new ErrorMessage($"invalid bestWpm on line {x.l} file {hardWordsPath}")
            ))
        .ToList();

    return words;
}

void RunHardMode()
{
    var words = LoadHardWords();

    Console.WriteLine("Select one:");
    foreach (var ((word, passCount, bestWpm), i) in words.Select((x, i) => (x, i + 1)))
    {
        Console.WriteLine($"{i}) {word}\t\t(Pass count: {passCount} | Best WPM:{bestWpm})");
    }

    uint? selectedIndex = null;
    while (selectedIndex is null)
    {
        Console.Write("? ");
        var key = Console.ReadLine();

        if (uint.TryParse(key, out var keyInt) && keyInt is not 0 && keyInt <= words.Count)
        {
            selectedIndex = keyInt - 1;
        }
    }

    var selectedWord = words[(int)selectedIndex.Value];
    PracticeWord(selectedWord.word, wpmThershold);

    Console.WriteLine($"{selectedWord.bestWpm:0} -> {bestWpm:0} ({(bestWpm > selectedWord.bestWpm ? "+" : "")}{bestWpm - selectedWord.bestWpm:0})");
}

internal enum Mode { Text, Char, Hard }

public class ErrorMessage(string? message) : Exception(message);
public class ExitException() : Exception;