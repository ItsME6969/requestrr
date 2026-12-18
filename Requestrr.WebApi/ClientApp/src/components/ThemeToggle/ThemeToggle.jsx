import { useEffect, useState } from "react";
import { useDispatch, useSelector } from "react-redux";
import { getSettings, saveTheme } from "../../store/actions/SettingsActions";

function ThemeToggle() {
  const dispatch = useDispatch();
  const initialTheme = document.documentElement.dataset.theme === "dark" ? "dark" : "light";
  const savedTheme = useSelector(state => state.settings.theme || initialTheme);
  const [theme, setTheme] = useState(initialTheme);
  const [isSaving, setIsSaving] = useState(false);

  useEffect(() => {
    dispatch(getSettings());
  }, [dispatch]);

  useEffect(() => {
    setTheme(savedTheme);
    document.documentElement.dataset.theme = savedTheme;
  }, [savedTheme]);

  const toggleTheme = () => {
    const nextTheme = theme === "dark" ? "light" : "dark";
    document.documentElement.classList.add("theme-transitioning");
    setTheme(nextTheme);
    document.documentElement.dataset.theme = nextTheme;
    try {
      window.localStorage.setItem("requestrr-theme", nextTheme);
    } catch (error) {
      // A blocked storage implementation should not prevent theme switching.
    }
    window.setTimeout(() => {
      document.documentElement.classList.remove("theme-transitioning");
    }, 760);
    setIsSaving(true);
    dispatch(saveTheme(nextTheme)).finally(() => setIsSaving(false));
  };

  const isDark = theme === "dark";
  const nextThemeName = isDark ? "Classic Light" : "Neon Aurora";

  return (
    <button
      className="theme-toggle"
      type="button"
      onClick={toggleTheme}
      disabled={isSaving}
      aria-label={`Switch to ${nextThemeName} theme`}
      title={`Switch to ${nextThemeName} theme`}
    >
      <i className={`fas ${isDark ? "fa-sun" : "fa-moon"}`} />
      <span>{isDark ? "Classic Light" : "Neon Aurora"}</span>
    </button>
  );
}

export default ThemeToggle;
