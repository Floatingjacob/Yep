namespace Yep.Core.Configuration
{
    internal static class Parser
    {
        internal static void ParseAndLoad(string ConfigurationFilePath)
        {
            string[] rawConfig = File.ReadAllLines(ConfigurationFilePath);
            Configuration.Category category = Configuration.Category.Maze;

            foreach (string line in rawConfig)
            {
                int p = 0;
                string buffer = "";
                bool categoryTag = false;

                while (line.Length > p)
                {
                    switch (line[p])
                    {
                        case '[':
                            categoryTag = true;
                            break;
                        case ']':
                            if (!categoryTag)
                                break;
                            categoryTag = false;

                            if (!Enum.TryParse(buffer, out category))
                            {
                                c.colorPrintln($"**red**Error in parsing configuration: \"{buffer}\" is not a valid category. Ignoring...");
                                Console.ReadKey();
                                break;
                            }
                            buffer = "";
                            break;
                        case '=':

                            foreach (Configuration.ConfigOption option in Configuration.Options[category])
                            {
                                if (StringComparer.OrdinalIgnoreCase.Equals(option.Id, buffer))
                                {
                                    if (option.Type.IsEnum)
                                    {
                                        try
                                        {
                                            object value = Enum.Parse(option.Type, line.Substring(p + 1));
                                            option.Set(value);
                                        }
                                        catch (ArgumentException)
                                        {
                                            c.colorPrintln($"**red**Error in parsing configuration: \"{line.Substring(p + 1)}\" is not a valid value for option \"{option.Id}\". Setting to default value...");
                                            option.Set(option.DefaultValue);
                                            Configuration.Save();
                                            Console.ReadKey();
                                        }
                                    }
                                    else
                                    {
                                        try { option.Set(Convert.ChangeType(line.Substring(p + 1), option.Type)); }
                                        catch (Exception)
                                        {
                                            c.colorPrintln($"**red**Error in parsing configuration: \"{line.Substring(p + 1)}\" is not a valid value for option \"{option.Id}\". Setting to default value...");
                                            option.Set(option.DefaultValue);
                                            Configuration.Save();
                                            Console.ReadKey();
                                        }
                                    }
                                    buffer = "";
                                    break;
                                }
                            }
                            break;
                        default:
                            buffer += line[p];
                            break;
                    }
                    p++;
                }
            }
        }
    }
}
