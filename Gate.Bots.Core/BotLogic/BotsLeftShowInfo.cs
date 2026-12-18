using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Bots.BotLogic
{
    public class BotsLeftShowInfo : INotifyPropertyChanged
    {
        private string _accountPrefix;
        public string AccountPrefix
        {
            get => _accountPrefix;
            set
            {
                if (_accountPrefix != value)
                {
                    _accountPrefix = value;
                    OnPropertyChanged(nameof(AccountPrefix));
                }
            }
        }

        private int _botCount;
        public int BotCount
        {
            get => _botCount;
            set
            {
                if (_botCount != value)
                {
                    _botCount = value;
                    OnPropertyChanged(nameof(BotCount));
                }
            }
        }

        private volatile int _onlineCount;
        public int OnlineCount
        {
            get => _onlineCount;

        }

        public int LastSecOnlineCount
        {
            get;
            set;
        }


        public int OfflineCount
        {
            get
            {
                return BotCount - OnlineCount;
            }

        }

        private int _loginQps;
        public int LoginQps
        {
            get => _loginQps;
            set
            {
                if (_loginQps != value)
                {
                    _loginQps = value;
                    OnPropertyChanged(nameof(LoginQps));
                }
            }
        }

        private int _successCount;
        public int SuccessCount
        {
            get => _successCount;
            set
            {
                if (_successCount != value)
                {
                    _successCount = value;
                    OnPropertyChanged(nameof(SuccessCount));
                }
            }
        }

        private int _failtCount;
        public int FailtCount
        {
            get => _failtCount;
            set
            {
                if (_failtCount != value)
                {
                    _failtCount = value;
                    OnPropertyChanged(nameof(FailtCount));
                }
            }
        }
        private int _loopNum;
        public int LoopNum
        {
            get => _loopNum;
            set
            {
                if (_loopNum != value)
                {
                    _loopNum = value;
                    OnPropertyChanged(nameof(LoopNum));
                }
            }
        }
        private string _execButtonText = "执行";
        public string ExecButtonText
        {
            get => _execButtonText;
            set
            {
                if (_execButtonText != value)
                {
                    _execButtonText = value;
                    OnPropertyChanged(nameof(ExecButtonText));
                }
            }
        }
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }


        public void IncrementOnlineCount()
        {
            Interlocked.Increment(ref _onlineCount);

            OnPropertyChanged(nameof(OnlineCount));
            OnPropertyChanged(nameof(OfflineCount));
        }

        public void DecrementOnlineCount()
        {
            Interlocked.Decrement(ref _onlineCount);
            OnPropertyChanged(nameof(OnlineCount));
            OnPropertyChanged(nameof(OfflineCount));
        }
    }
}
