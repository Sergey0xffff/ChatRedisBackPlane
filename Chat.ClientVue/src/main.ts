import { createApp } from 'vue'
import App from './App.vue'
import Antd from 'ant-design-vue'
import 'ant-design-vue/dist/reset.css'
import router from './router'
import { createPinia } from 'pinia'
import i18n from './i18n'

// добавляем глобальные стили
import './styles/common.css'

const pinia = createPinia()
const app = createApp(App)
app.use(router)
app.use(Antd)
app.use(pinia)
app.use(i18n)
app.mount('#app')
