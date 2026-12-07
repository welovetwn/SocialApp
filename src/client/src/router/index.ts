import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import ArticlesView from '../views/ArticlesView.vue'
import EditPostView from '../views/EditPostView.vue'
import FollowingView from '../views/FollowingView.vue'
import HomeView from '../views/HomeView.vue'
import LoginView from '../views/LoginView.vue'
import NewPostView from '../views/NewPostView.vue'
import PostDetailView from '../views/PostDetailView.vue'
import ProfileView from '../views/ProfileView.vue'
import RegisterView from '../views/RegisterView.vue'
import SettingsProfileView from '../views/SettingsProfileView.vue'
import TagPostsView from '../views/TagPostsView.vue'
import TagsView from '../views/TagsView.vue'
import VlogsView from '../views/VlogsView.vue'

export const router = createRouter({
  history: createWebHistory(),
  linkActiveClass: 'is-active',
  routes: [
    { path: '/', name: 'home', component: HomeView },
    { path: '/following', name: 'following', component: FollowingView },
    { path: '/articles', name: 'articles', component: ArticlesView },
    { path: '/vlogs', name: 'vlogs', component: VlogsView },
    { path: '/tags', name: 'tags', component: TagsView },
    { path: '/tags/:slug', name: 'tag-posts', component: TagPostsView },
    { path: '/posts/new', name: 'new-post', component: NewPostView, meta: { requiresAuth: true } },
    { path: '/posts/:id/edit', name: 'edit-post', component: EditPostView, meta: { requiresAuth: true } },
    { path: '/login', name: 'login', component: LoginView, meta: { requiresGuest: true } },
    { path: '/register', name: 'register', component: RegisterView, meta: { requiresGuest: true } },
    { path: '/settings/profile', name: 'settings-profile', component: SettingsProfileView, meta: { requiresAuth: true } },
    { path: '/@:handle', name: 'profile', component: ProfileView },
    { path: '/@:handle/:slug', name: 'post-detail', component: PostDetailView },
  ],
  scrollBehavior: () => ({ top: 0 }),
})

router.beforeEach((to) => {
  const authStore = useAuthStore()

  if (to.meta.requiresAuth && !authStore.isAuthenticated) {
    return {
      name: 'login',
      query: { redirect: to.fullPath },
    }
  }

  if (to.meta.requiresGuest && authStore.isAuthenticated) {
    return { name: 'home' }
  }

  return true
})
