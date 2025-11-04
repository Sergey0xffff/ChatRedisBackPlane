<template>
  <div class="container-420">
    <Card class="mb-16">
      <TypographyTitle :level="4" class="mt-0">{{ t('login.registerButton') }}</TypographyTitle>
      <Form layout="vertical" @finish="onFinishRegister" :model="registerForm">
        <FormItem :label="t('login.username')" name="username" :rules="[{ required: true }]">
          <Input v-model:value="registerForm.username" :placeholder="t('login.username')" />
        </FormItem>
        <FormItem :label="t('login.password')" name="password" :rules="[{ required: true }]">
          <InputPassword v-model:value="registerForm.password" :placeholder="t('login.password')" />
        </FormItem>
        <FormItem :label="t('login.roles')" name="roles">
          <Input v-model:value="registerForm.roles" placeholder="e.g. User,Admin" />
        </FormItem>
        <FormItem>
          <Button html-type="submit" :loading="loading">{{ t('login.registerButton') }} &amp; {{ t('login.loginButton') }}</Button>
        </FormItem>
      </Form>
    </Card>

    <Card class="mt-16">
      <TypographyTitle :level="4" class="mt-0">{{ t('login.loginButton') }}</TypographyTitle>
      <Form layout="vertical" @finish="onFinishLogin" :model="loginForm">
        <FormItem :label="t('login.username')" name="username" :rules="[{ required: true }]">
          <Input v-model:value="loginForm.username" :placeholder="t('login.username')" />
        </FormItem>
        <FormItem :label="t('login.password')" name="password" :rules="[{ required: true }]">
          <InputPassword v-model:value="loginForm.password" :placeholder="t('login.password')" />
        </FormItem>
        <FormItem>
          <Button type="primary" html-type="submit" :loading="loading">{{ t('login.loginButton') }}</Button>
        </FormItem>
      </Form>
    </Card>
  </div>
</template>

<script setup lang="ts">
import { reactive, ref, onMounted } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter, useRoute } from 'vue-router'
import { message as antdMessage, Card, TypographyTitle, FormItem, InputPassword, Input, Form, Button } from 'ant-design-vue'
import { AuthService } from '../services/AuthService'
import { useAppStore } from '../stores/appStore'

const { t } = useI18n()
const router = useRouter()
const route = useRoute()
const app = useAppStore()

const loading = ref(false)
const registerForm = reactive({ username: '', password: '', roles: '' })
const loginForm = reactive({ username: '', password: '' })

onMounted(() => {
  if (app.username) {
    registerForm.username = app.username
    loginForm.username = app.username
  }
})

async function onFinishRegister() {
  loading.value = true
  try {
    const roles = registerForm.roles
      .split(',')
      .map(r => r.trim())
      .filter(r => r.length > 0)
    await AuthService.register(registerForm.username, registerForm.password, roles)
    antdMessage.success('Registered — logging in...')
    loginForm.username = registerForm.username
    loginForm.password = registerForm.password
    await onFinishLogin(true)
  } catch (err: any) {
    console.error(err)
    antdMessage.error(err?.message || 'Register failed')
  } finally { loading.value = false }
}

async function onFinishLogin(skipLoading = false) {
  if (!skipLoading) loading.value = true
  try {
    const token = await AuthService.login(loginForm.username, loginForm.password)
    app.setToken(token)
    app.setUsername(loginForm.username)
    antdMessage.success('Logged in')
    const redirect = (route.query.redirect as string) || '/chat'
    router.replace(redirect)
  } catch (err: any) {
    console.error(err)
    antdMessage.error(err?.message || 'Login failed')
  } finally { if (!skipLoading) loading.value = false }
}
</script>
