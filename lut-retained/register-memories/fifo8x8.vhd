-- Ejerce: FIFO de 8 palabras de 8 bits en registros con punteros, contador de ocupacion, banderas full/empty y lectura sincrona.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity rm_fifo8x8 is
  port (
    clk   : in  std_logic;
    rst   : in  std_logic;
    wr    : in  std_logic;
    rd    : in  std_logic;
    din   : in  std_logic_vector(7 downto 0);
    dout  : out std_logic_vector(7 downto 0);
    full  : out std_logic;
    empty : out std_logic
  );
end entity rm_fifo8x8;

architecture rtl of rm_fifo8x8 is
  type buf_t is array (0 to 7) of std_logic_vector(7 downto 0);
  signal buf    : buf_t := (others => (others => '0'));
  signal wp, rp : unsigned(2 downto 0) := (others => '0');
  signal count  : integer range 0 to 8 := 0;
  signal do_wr, do_rd : boolean;
begin
  do_wr <= wr = '1' and count /= 8;
  do_rd <= rd = '1' and count /= 0;

  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        wp    <= (others => '0');
        rp    <= (others => '0');
        count <= 0;
        dout  <= (others => '0');
      else
        if do_wr then
          buf(to_integer(wp)) <= din;
          wp <= wp + 1;
        end if;
        if do_rd then
          dout <= buf(to_integer(rp));
          rp   <= rp + 1;
        end if;
        if do_wr and not do_rd then
          count <= count + 1;
        elsif do_rd and not do_wr then
          count <= count - 1;
        end if;
      end if;
    end if;
  end process;

  full  <= '1' when count = 8 else '0';
  empty <= '1' when count = 0 else '0';
end architecture rtl;
