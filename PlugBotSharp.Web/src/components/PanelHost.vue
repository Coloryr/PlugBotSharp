<script setup>
import PanelButtons from './PanelButtons.vue'
import PanelHtml from './PanelHtml.vue'
import QQBotView from './qq/QQBotView.vue'
import QQPanelsView from './qq/QQPanelsView.vue'

defineProps({
  // 组件 / 实例上报的视图
  view: { type: Object, required: true },
  // 接口前缀，例如 admin/instances/{uuid}
  path: { type: String, required: true }
})
</script>

<template>
  <section class="panel-host" :class="{ 'panel-host-flat': !!view.html }">
    <header class="panel-host-head">
      <h3>{{ view.title || '自定义面板' }}</h3>
      <p v-if="view.description" class="meta">{{ view.description }}</p>
    </header>

    <div v-if="view.buttons && view.buttons.length" class="panel-buttons">
      <PanelButtons :buttons="view.buttons" :path="path" />
    </div>

    <PanelHtml v-if="view.html" :html="view.html" :path="path" />
    <QQBotView v-else-if="view.kind === 'qq.bot'" :path="path" />
    <QQPanelsView
      v-else-if="view.kind === 'qq.panels'"
      :key="view.title + ':' + ((view.data && view.data.scope) || '')"
      :path="path"
      :fixed-scope="(view.data && view.data.scope) || ''"
    />
  </section>
</template>