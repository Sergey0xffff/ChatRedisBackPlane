import { createI18n } from 'vue-i18n';
import en from './locales/en.json';
import ru from './locales/ru.json';

const getBrowserLanguage = () => {
  const lang = navigator.language.split('-')[0];
  return ['en', 'ru'].includes(lang) ? lang : 'en';
};

const i18n = createI18n({
  legacy: false,
  locale: localStorage.getItem('language') || getBrowserLanguage(),
  fallbackLocale: 'en',
  messages: {
    en,
    ru,
  },
});

export default i18n;

