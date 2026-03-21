<template>
  <OnlineGame :game-id="gameId" />
</template>

<script setup lang="ts">
import OnlineGame from '~~/components/Game/OnlineGame.vue'

const route = useRoute()
const { init, isLoggedIn } = useAuth()

const gameId = Number(route.params.id)

onMounted(() => {
  init()
  if (!isLoggedIn.value) {
    navigateTo('/login')
  }
})
</script>
