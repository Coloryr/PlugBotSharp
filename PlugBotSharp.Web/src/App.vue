<script setup>
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { api, setUnauthorizedHandler } from './api'
import { auth, clearAuth, logout, refreshAuth } from './auth'
import OverviewView from './components/OverviewView.vue'
import ComponentsView from './components/ComponentsView.vue'
import InstancesView from './components/InstancesView.vue'
import AccountsView from './components/AccountsView.vue'
import DebugView from './components/DebugView.vue'
import MessagesView from './components/MessagesView.vue'
import SettingsView from './components/SettingsView.vue'
import LoginView from './components/LoginView.vue'
import SetupView from './components/SetupView.vue'
import ToastHost from './components/ToastHost.vue'

const nav = [
  {
    group: '工作台',
    items: [
      { key: 'overview', label: '概览', icon: 'M4 4h7v7H4zM13 4h7v4h-7zM13 10h7v10h-7zM4 13h7v7H4z' },
      { key: 'components', label: '组件', icon: 'M12 3 3 8v8l9 5 9-5V8l-9-5Zm0 2.2 6.6 3.7L12 12.6 5.4 8.9 12 5.2ZM5 10.5l6 3.4v5.6l-6-3.4v-5.6Zm8 9v-5.6l6-3.4v5.6l-6 3.4Z' },
      { key: 'instances', label: '实例', icon: 'M5 4h14a2 2 0 0 1 2 2v3a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2Zm0 9h14a2 2 0 0 1 2 2v3a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-3a2 2 0 0 1 2-2Zm2-6.5h.01M7 15.5h.01' }
    ]
  },
  {
    group: '工具',
    items: [
      { key: 'messages', label: '消息', icon: 'M4 5h16v3H4zM4 10.5h16v3H4zM4 16h10v3H4z' },
      { key: 'debug', label: '调试', icon: 'M4 5h16a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H9l-5 4V5Z' },
      { key: 'accounts', label: '账户', icon: 'M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7Zm7.5 0a3 3 0 1 0 0-6 3 3 0 0 0 0 6ZM2 20c0-3.4 3.1-6 7-6s7 2.6 7 6H2Zm14.6-5.6c2.6.5 4.4 2.5 4.4 5.6h-4c0-2.2-.7-4.1-1.9-5.4.5-.1 1-.2 1.5-.2Z' }
    ]
  }
]

const pages = {
  overview: { title: '概览', sub: '运行状态、组件与实例的实时情况' },
  components: { title: '组件', sub: '安装、加载、启用和配置组件' },
  instances: { title: '实例', sub: '按代理创建实例并配置连接参数' },
  messages: { title: '消息', sub: '收到和发出的消息记录，可以按条件筛选' },
  debug: { title: '调试', sub: '模拟一条消息，看插件如何回复' },
  accounts: { title: '账户', sub: '管理面板账户和登录会话' }
}

const allKeys = nav.flatMap(x => x.items.map(i => i.key))

const route = ref(parseHash())
const overview = ref(null)
const online = ref(false)
const updatedAt = ref('')
const bootError = ref('')
const sidebarOpen = ref(false)

/**
 * 当前高亮哪个导航项：设置页跟着组件 / 实例走
 */
const tab = computed(() => {
  if (route.value.view === 'config') {
    return route.value.kind === 'component' ? 'components' : 'instances'
  }

  return route.value.view
})

const page = computed(() => {
  if (route.value.view === 'config') {
    return {
      title: route.value.kind === 'component' ? '组件设置' : '实例设置',
      sub: route.value.kind === 'component' ? '修改组件的配置项，保存后自动重载' : '修改实例的连接参数，保存后自动重载'
    }
  }

  return pages[route.value.view] || pages.overview
})

const viewKey = computed(() => (route.value.view === 'config' ? 'config/' + route.value.id : route.value.view))
const userInitial = computed(() => (auth.user?.user || '?').slice(0, 1).toUpperCase())

/**
 * 解析地址栏 hash：普通页签，或者 config/{component|instance}/{id}
 */
function parseHash() {
  const raw = decodeURI(location.hash.replace('#', ''))
  const parts = raw.split('/')

  if (parts[0] === 'config' && (parts[1] === 'component' || parts[1] === 'instance') && parts.length > 2) {
    return { view: 'config', kind: parts[1], id: parts.slice(2).join('/') }
  }

  return { view: allKeys.includes(raw) ? raw : 'overview' }
}

/**
 * 切换页签并同步 hash
 * @param {string} key 页签
 */
function select(key) {
  sidebarOpen.value = false

  if (route.value.view === key) {
    window.scrollTo({ top: 0, behavior: 'smooth' })
    return
  }

  location.hash = key
}

function onHashChange() {
  route.value = parseHash()
  window.scrollTo({ top: 0, behavior: 'smooth' })
}

/**
 * 拉取总览，顺便刷新连接状态
 */
async function refresh() {
  try {
    const res = await api.get('admin/overview')
    overview.value = res.data
    online.value = true
    updatedAt.value = new Date().toLocaleTimeString()
  } catch {
    online.value = false
  }
}

let timer = null

function startPolling() {
  stopPolling()
  refresh()
  timer = setInterval(refresh, 5000)
}

function stopPolling() {
  if (timer) {
    clearInterval(timer)
    timer = null
  }
}

/**
 * 读取登录状态
 */
async function boot() {
  try {
    await refreshAuth()
  } catch (e) {
    bootError.value = e.message
    auth.loaded = true
  }
}

async function doLogout() {
  await logout()
}

watch(
  () => auth.authenticated,
  value => {
    if (value) {
      startPolling()
    } else {
      stopPolling()
    }
  }
)

watch(
  () => route.value,
  value => {
    document.title = (value.view === 'config' ? '设置' : pages[value.view]?.title || '管理面板') + ' · PlugBotSharp'
  }
)

onMounted(async () => {
  setUnauthorizedHandler(() => clearAuth())
  window.addEventListener('hashchange', onHashChange)

  await boot()

  if (auth.authenticated) {
    startPolling()
  }
})

onBeforeUnmount(() => {
  stopPolling()
  window.removeEventListener('hashchange', onHashChange)
})
</script>

<template>
  <div v-if="!auth.loaded" class="boot">
    <span v-if="bootError" class="error">{{ bootError }}</span>
    <span v-else class="boot-text">正在连接面板…</span>
  </div>

  <SetupView v-else-if="!auth.initialized" />

  <LoginView v-else-if="!auth.authenticated" />

  <div v-else class="shell">
    <div v-if="sidebarOpen" class="side-mask" @click="sidebarOpen = false" />

    <aside class="sidebar" :class="{ open: sidebarOpen }">
      <div class="side-brand">
        <span class="logo">PB</span>
        <span class="brand-text">
          <strong>PlugBotSharp</strong>
          <small>管理面板</small>
        </span>
      </div>

      <nav class="side-nav">
        <div v-for="group in nav" :key="group.group" class="nav-group">
          <p class="nav-title">{{ group.group }}</p>
          <button
            v-for="item in group.items"
            :key="item.key"
            class="nav-item"
            :class="{ active: tab === item.key }"
            @click="select(item.key)"
          >
            <svg viewBox="0 0 24 24" aria-hidden="true"><path :d="item.icon" /></svg>
            <span>{{ item.label }}</span>
          </button>
        </div>
      </nav>

      <div class="side-foot">
        <span class="side-dot" :class="{ ok: online }" />
        <span>{{ online ? '服务已连接' : '连接已断开' }}</span>
      </div>
    </aside>

    <div class="main">
      <header class="topbar">
        <div class="topbar-inner">
        <button class="icon-btn menu" @click="sidebarOpen = true">
          <svg viewBox="0 0 24 24"><path d="M4 7h16M4 12h16M4 17h16" /></svg>
        </button>

        <div class="page-title">
          <h1>{{ page.title }}</h1>
          <p>{{ page.sub }}</p>
        </div>

        <span class="spacer" />

        <span class="meta hide-sm">
          更新于 {{ updatedAt || '—' }}
        </span>

        <button class="icon-btn" title="立即刷新" @click="refresh">
          <svg viewBox="0 0 24 24"><path d="M20 12a8 8 0 1 1-2.3-5.7M20 4v5h-5" /></svg>
        </button>

        <span class="badge" :class="online ? 'ok' : 'bad'">
          <span class="dot" />
          {{ online ? '已连接' : '连接断开' }}
        </span>

        <div class="user">
          <span class="avatar">{{ userInitial }}</span>
          <span class="user-name hide-sm">{{ auth.user?.user }}</span>
          <button class="btn ghost sm" @click="doLogout">退出</button>
        </div>
        </div>
      </header>

      <main class="content">
        <Transition name="view" mode="out-in">
          <div :key="viewKey" class="view">
            <OverviewView v-if="route.view === 'overview'" :overview="overview" />
            <ComponentsView v-else-if="route.view === 'components'" />
            <InstancesView v-else-if="route.view === 'instances'" />
            <MessagesView v-else-if="route.view === 'messages'" />
            <DebugView v-else-if="route.view === 'debug'" />
            <SettingsView v-else-if="route.view === 'config'" :kind="route.kind" :id="route.id" />
            <AccountsView v-else />
          </div>
        </Transition>
      </main>

      <footer class="footer">
        数据每 5 秒自动刷新<template v-if="updatedAt"> · 上次更新 {{ updatedAt }}</template>
      </footer>
    </div>

    <ToastHost />
  </div>
</template>
