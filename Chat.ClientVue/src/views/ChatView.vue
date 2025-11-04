<template>
  <div class="container-800">
    <div class="row-between mb-8">
      <TypographyTitle :level="3" class="m-0">{{ t('chat.title') }}</TypographyTitle>
      <div class="row gap-8">
        <div
          class="status-dot"
          :class="{
            'is-connected': connected,
            'is-connecting': connecting && !connected,
            'is-disconnected': !connected && !connecting
          }"
        />
        <div class="status-text">{{ connected ? 'Connected' : (connecting ? 'Connecting...' : 'Disconnected') }}</div>
      </div>
    </div>

    <InputSearch
      v-model:value="search"
      placeholder="Search messages..."
      @change="onSearchChange"
      class="mb-16"
    />

    <div ref="listRef" class="messages-list mb-16">
      <List bordered :data-source="messages">
        <template #renderItem="{ item }">
          <ListItem>
            <TypographyText strong>{{ item.senderId }}</TypographyText>
            <span>: {{ item.text }}</span>
            <TypographyText type="secondary" class="ml-8">
              {{ new Date(item.createdAt).toLocaleTimeString() }}
            </TypographyText>
          </ListItem>
        </template>
      </List>
    </div>

    <Pagination
      :current="page"
      :page-size="pageSize"
      @change="p => (page = p)"
      class="center mb-16"
    />

    <Space class="full-width">
      <Input v-model:value="newMessage" :placeholder="t('chat.inputPlaceholder')" @pressEnter="handleSend" class="flex-1" />
      <Button type="primary" :disabled="!connected" @click="handleSend">{{ t('chat.sendButton') }}</Button>
    </Space>

    <div class="mt-12 border-top-dashed pt-12">
      <template v-if="errors.length > 0">
        <div class="errors">
          <div class="row-between">
            <strong>Errors:</strong>
            <div>
              <Button size="small" @click="errors = []">Clear errors</Button>
            </div>
          </div>
          <ul class="list-compact">
            <li v-for="(e, i) in errors" :key="i" class="text-sm">{{ e }}</li>
          </ul>
        </div>
      </template>
      <template v-else>
        <div class="section-muted">No recent errors.</div>
      </template>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, watch, onMounted, nextTick, onBeforeUnmount } from 'vue'
import { useI18n } from 'vue-i18n'
import { TypographyTitle, Input, Button, Pagination, InputSearch, List, ListItem, Space, TypographyText} from 'ant-design-vue'
import type { ChatMessage } from '../types/ChatMessage'
import { ChatHub } from '../services/ChatHub'
import { useAppStore } from '../stores/appStore'

const { t } = useI18n()
const app = useAppStore()

const messages = ref<ChatMessage[]>([])
const connected = ref(false)
const connecting = ref(false)
const page = ref(1)
const pageSize = ref(10)
const search = ref('')
const newMessage = ref('')
const listRef = ref<HTMLElement | null>(null)
let hub: ChatHub | null = null

onMounted(async () => {
  if (app.token && app.username) {
    await connect()
  }
})

onBeforeUnmount(async () => {
  await disconnect()
})

watch(messages, async () => {
  await nextTick()
  const el = listRef.value
  if (el) el.scrollTop = el.scrollHeight
})

async function ensureHub() {
  if (!hub && app.username) {
    hub = new ChatHub('global', app.username)
  }
  return hub
}

async function connect() {
  if (!app.token || !app.username) return
  const h = await ensureHub()
  if (!h) return
  connecting.value = true
  try {
    await h.connect(
      (history) => {
        const sorted = [...history].sort((a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime())
        messages.value = sorted
      },
      (msg) => {
        const next = [...messages.value, msg]
        next.sort((a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime())
        messages.value = next
      }
    )
    connected.value = true
  } catch (err) {
    console.error('Failed to start chat connection', err)
  } finally {
    connecting.value = false
  }
}

async function disconnect() {
  if (!hub) return
  try { await hub.disconnect() } finally { connected.value = false }
}

async function handleSend() {
  if (!connected.value || !hub) return
  if (newMessage.value.trim()) {
    try {
      await hub.send('global', newMessage.value)
      newMessage.value = ''
    } catch (err) {
      console.error('Failed to send message', err)
    }
  }
}

function onSearchChange() {
  page.value = 1
}

watch([page, pageSize, search, connected], async ([p, ps, s, isConnected]) => {
  if (!isConnected || !hub) return
  try {
    const history = await hub.load('global', p as number, ps as number, s as string)
    const sorted = [...history].sort((a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime())
    messages.value = sorted
  } catch (err) {
    console.error('Failed to load chat history', err)
  }
})

const errors = ref<string[]>([])
</script>

