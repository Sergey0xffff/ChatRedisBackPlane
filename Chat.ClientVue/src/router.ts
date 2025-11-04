import { createRouter, createWebHistory, type NavigationGuardNext, type RouteLocationNormalized } from 'vue-router'
import LoginView from './views/LoginView.vue'
import ChatView from './views/ChatView.vue'
import { useAppStore } from './stores/appStore'

const routes = [
  { path: '/', redirect: '/chat' },
  { path: '/login', name: 'login', component: LoginView, meta: { public: true } },
  { path: '/chat', name: 'chat', component: ChatView }
]

const router = createRouter({
  history: createWebHistory(),
  routes
})

router.beforeEach((to: RouteLocationNormalized, _from: RouteLocationNormalized, next: NavigationGuardNext) => {
  const store = useAppStore()
  const isPublic = Boolean(to.meta.public)
  const isAuthed = store.isAuthenticated
  if (!isPublic && !isAuthed) {
    next({ name: 'login', query: { redirect: to.fullPath } })
  } else if (to.name === 'login' && isAuthed) {
    next({ name: 'chat' })
  } else {
    next()
  }
})

export default router
