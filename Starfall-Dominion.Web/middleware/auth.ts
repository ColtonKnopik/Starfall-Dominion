export default defineNuxtRouteMiddleware((to) => {
  if (!import.meta.client) return

  const token = localStorage.getItem('accessToken')
  if (!token && to.path.startsWith('/online')) {
    return navigateTo('/login')
  }
})
