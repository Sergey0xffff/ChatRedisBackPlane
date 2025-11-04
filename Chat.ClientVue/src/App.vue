<template>
  <ConfigProvider :theme="{ algorithm: dark ? theme.darkAlgorithm : theme.defaultAlgorithm }">
    <Layout class="min-h-screen">
      <LayoutHeader class="bg-white px-24 row-between">
        <div class="text-18 font-semibold">Chat</div>
        <div class="row gap-12">
          <Button type="link" @click="$router.push('/chat')">{{ t('chat.title') }}</Button>
          <Button type="link" @click="$router.push('/login')">{{ t('login.loginButton') }}</Button>

          <Select v-model:value="language" @change="onLanguageChange" style="width: 120px">
            <SelectOption value="en">English</SelectOption>
            <SelectOption value="ru">Русский</SelectOption>
          </Select>

          <div class="row gap-8" :title="dark ? 'Dark theme' : 'Light theme'">
            <span class="text-muted">{{ dark ? 'Dark' : 'Light' }}</span>
            <Switch v-model:checked="dark" />
          </div>

          <template v-if="app.username">
            <div class="text-blue">User: {{ app.username }}</div>
            <Button danger @click="onLogout">Sign out</Button>
          </template>
        </div>
      </LayoutHeader>

      <LayoutContent class="p-24 flex justify-center">
        <router-view />
      </LayoutContent>
    </Layout>
  </ConfigProvider>
</template>

<script setup lang="ts">
import { ref, watch, onMounted } from 'vue'
import { useI18n } from 'vue-i18n'
import { useAppStore } from './stores/appStore'
import { message as antdMessage, theme, ConfigProvider, Layout, LayoutHeader, Button, Switch, LayoutContent, Select, SelectOption } from 'ant-design-vue'
import { AuthService } from './services/AuthService'

const { t, locale } = useI18n()
const app = useAppStore()
const dark = ref(false)
const language = ref(locale.value)

onMounted(() => {
  app.loadTheme()
  dark.value = app.darkTheme
})

watch(dark, (v) => app.setDarkTheme(!!v))

const onLanguageChange = (lang: any) => {
  locale.value = lang
  localStorage.setItem('language', lang)
}

async function onLogout() {
  try { await AuthService.logout() } catch {}
  app.clearAuth()
  antdMessage.success('Signed out')
}
</script>

<style scoped>
</style>
